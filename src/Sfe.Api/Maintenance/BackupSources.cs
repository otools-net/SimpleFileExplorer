using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core;
using Otools.Net.Sfe.Core.Backup;
using Otools.Net.Sfe.Core.Branding;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Upgrades;

namespace Otools.Net.Sfe.Api.Maintenance;

/// <summary>
/// What a backup holds: the database of <c>ConnectionStrings:Sfe</c> (accounts, spaces, the first library's index), the
/// index of every other library, the settings file and the branding's pictures, the installation file and the
/// configuration files of the content root. Read without the libraries' services, so that it works while the install
/// waits for its update too.
/// </summary>
public sealed class BackupSources(
    IConfiguration configuration,
    IWebHostEnvironment environment,
    IDbContextFactory<AccessDbContext> dbFactory,
    SettingsStore settings,
    BrandingImages branding,
    BackupWriter writer,
    InstallationSettings installation,
    ILogger<BackupSources> logger
)
{
    /// <param name="installedVersion">The version the databases belong to
    /// (<see cref="MigrationCoordinator.DatabaseVersion"/>).</param>
    /// <param name="cancellationToken">Stops the backup.</param>
    public async Task<BackupArchive> WriteAsync(string? installedVersion, CancellationToken cancellationToken = default)
    {
        var notes = new List<string>();
        var databases = await DatabasesAsync(notes, cancellationToken);
        return await writer.WriteAsync(
            new BackupContents(installedVersion, Api.AppVersion.Version, databases, ConfigFiles(), notes),
            cancellationToken
        );
    }

    /// <summary>The first space's database (accounts, spaces, settings, its index), then the other spaces'.</summary>
    private async Task<List<BackupDatabase>> DatabasesAsync(List<string> notes, CancellationToken cancellationToken)
    {
        var contentRoot = environment.ContentRootPath;
        var provider = configuration
            .GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.Database)}")
            .Get<DatabaseOptions>()
            ?.Provider
            ?? DatabaseProvider.SqlServer;
        var main = configuration.GetConnectionString(ServiceCollectionExtensions.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ServiceCollectionExtensions.ConnectionStringName}' is not configured."
            );
        var databases = new List<BackupDatabase>
        {
            new(
                Entry(provider, Resolve(provider, main, contentRoot), "databases"),
                "Accounts, spaces, settings and the index of the first space",
                provider,
                Resolve(provider, main, contentRoot)
            ),
        };

        foreach (var (slug, name, connectionString) in await TryListOtherLibrariesAsync(notes, cancellationToken))
        {
            var resolved = Resolve(
                provider,
                connectionString ?? TenantHost.ConnectionString(slug, configuration, contentRoot),
                contentRoot
            );
            databases.Add(
                new BackupDatabase(
                    Entry(provider, resolved, "databases/tenants"),
                    $"Index of the space {name} ({slug})",
                    provider,
                    resolved
                )
            );
        }

        return databases;
    }

    /// <summary>The settings files and the installation file, and the appsettings files beside the server.</summary>
    private List<BackupFile> ConfigFiles()
    {
        var files = new List<BackupFile>
        {
            new("config/settings.json", settings.FilePath),
            new("config/installation.json", installation.FilePath),
        };
        // The logo and the sign-in page's picture (agents/docs/features/branding.md), when given.
        foreach (var kind in Enum.GetValues<BrandingImageKind>())
        {
            if (branding.Find(kind) is { } image)
                files.Add(new BackupFile("config/branding/" + Path.GetFileName(image.Path), image.Path));
        }

        foreach (
            var name in new[]
            {
                "appsettings.json",
                "appsettings.Local.json",
                $"appsettings.{environment.EnvironmentName}.json",
            }.Distinct()
        )
        {
            files.Add(new BackupFile("config/" + name, Path.Combine(environment.ContentRootPath, name)));
        }

        return files;
    }

    /// <summary>
    /// The libraries but the first; none before 1.34.0 (no such table), nor when they can't be listed (logged, and
    /// said in <paramref name="notes"/>).
    /// </summary>
    private async Task<List<(string Slug, string Name, string? ConnectionString)>> TryListOtherLibrariesAsync(
        List<string> notes,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            if (!await InstalledVersion.HasTableAsync(db, "Tenants", cancellationToken))
                return [];
            // Only the columns needed: the model may be ahead of an install waiting for its update.
            return (
                await db
                    .Tenants.AsNoTracking()
                    .Where(t => !t.IsDefault)
                    .OrderBy(t => t.Slug)
                    .Select(t => new
                    {
                        t.Slug,
                        t.Name,
                        t.ConnectionString,
                    })
                    .ToListAsync(cancellationToken)
            ).Select(t => (t.Slug, t.Name, t.ConnectionString)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Backup: cannot list the spaces; only the first library's database is included");
            notes.Add(
                "The other spaces could not be listed: only the first library's database is included. " + ex.Message
            );
            return [];
        }
    }

    /// <summary>
    /// A relative SQLite file resolved against the content root, as the app does (without creating its folder).
    /// </summary>
    private static string Resolve(DatabaseProvider provider, string connectionString, string contentRoot)
    {
        if (provider != DatabaseProvider.Sqlite)
            return connectionString;
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (
            string.IsNullOrWhiteSpace(builder.DataSource)
            || builder.DataSource == ":memory:"
            || builder.DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
        )
        {
            return connectionString;
        }

        builder.DataSource = Path.GetFullPath(builder.DataSource, contentRoot);
        return builder.ToString();
    }

    private static string Entry(DatabaseProvider provider, string connectionString, string folder) =>
        provider switch
        {
            DatabaseProvider.Sqlite =>
                $"{folder}/{Path.GetFileName(new SqliteConnectionStringBuilder(connectionString).DataSource)}",
            DatabaseProvider.Postgres => $"{folder}/{PostgresDatabaseName(connectionString)}",
            _ => $"{folder}/{SqlServerDatabaseName(connectionString)}",
        };

    /// <summary>The database a PostgreSQL connection string names, or "database" when it names none.</summary>
    private static string PostgresDatabaseName(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString).Database is { Length: > 0 } name ? name : "database";

    /// <summary>The database a SQL Server connection string names, or "database" when it names none.</summary>
    private static string SqlServerDatabaseName(string connectionString) =>
        new SqlConnectionStringBuilder(connectionString).InitialCatalog is { Length: > 0 } name ? name : "database";
}
