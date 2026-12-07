using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Npgsql;
using Otools.Net.Sfe.Core;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Streaming;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Tenancy;

/// <summary>
/// The services of one library (<see cref="Core.ServiceCollectionExtensions.AddSfeCore"/>): its root, index, caches and
/// background workers, over the configuration with the library's own root, connection string and cache folder. What
/// the whole server shares (the server's settings, the ffmpeg limits, the log outputs) comes from the application.
/// </summary>
public sealed class TenantHost : IAsyncDisposable
{
    private readonly List<IHostedService> _workers;

    private TenantHost(TenantInfo tenant, ServiceProvider services, List<IHostedService> workers)
    {
        Tenant = tenant;
        Services = services;
        _workers = workers;
    }

    /// <summary>The library.</summary>
    public TenantInfo Tenant { get; }

    /// <summary>Its services.</summary>
    public ServiceProvider Services { get; }

    /// <summary>Builds the library's services and starts its background workers.</summary>
    public static async Task<TenantHost> StartAsync(
        TenantInfo tenant,
        IServiceProvider application,
        IConfiguration configuration,
        string contentRootPath,
        CancellationToken cancellationToken
    )
    {
        var tenantConfiguration = new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddInMemoryCollection(Overrides(tenant, configuration, contentRootPath))
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(tenantConfiguration);
        services.AddLogging(logging => logging.AddConfiguration(configuration.GetSection("Logging")));
        // The application's log outputs, as instances: the library's services don't dispose them. The server's log
        // marks the library's entries with it.
        foreach (var output in application.GetServices<ILoggerProvider>())
            services.AddSingleton(output is AuditLogProvider log ? log.ForTenant(tenant.Id) : output);
        AddServerServices(services, application);
        services.AddSfeCore(tenantConfiguration, contentRootPath, tenant.Id);
        services.AddSingleton<Core.Sync.Runs.IScheduledSyncRuns>(library =>
            ActivatorUtilities.CreateInstance<Endpoints.SyncJobs.ScheduledSyncRuns>(
                library,
                application,
                library,
                tenant.Id
            )
        );
        services.AddSingleton<IHostedService, TrickplayWorker>();
        services.AddSingleton<IHostedService, TaskScheduleWorker>();
        services.AddSingleton<IHostedService, KeepAliveWorker>();
        services.AddSingleton<IHostedService, UploadSweepWorker>();
        services.AddSingleton<IHostedService, ConnectionIndexWorker>();
        services.AddSingleton<IHostedService, FavouriteCleanupWorker>();
        services.AddSingleton<IHostedService, PhotoDetailsWorker>();
        services.AddSingleton<IHostedService, MusicTagsWorker>();
        services.AddSingleton<IHostedService, PictureHashWorker>();
        services.AddSingleton<IHostedService, WebhookEventsWorker>();
        services.AddSingleton<IHostedService, QuotaCountWorker>();
        var provider = services.BuildServiceProvider();

        await TryInitializeIndexAsync(provider, tenant, configuration, cancellationToken);

        var workers = provider.GetServices<IHostedService>().ToList();
        foreach (var worker in workers)
            await worker.StartAsync(cancellationToken);
        return new TenantHost(tenant, provider, workers);
    }

    /// <summary>
    /// The library's index database created or updated (unless the configuration says not to); a failure is logged
    /// and the library starts all the same: browsing works without the index, search and scan report the problem.
    /// </summary>
    private static async Task TryInitializeIndexAsync(
        ServiceProvider provider,
        TenantInfo tenant,
        IConfiguration configuration,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var migrate = configuration
                .GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.Database)}")
                .Get<DatabaseOptions>()
                ?.MigrateOnStartup
                ?? true;
            if (migrate)
                await provider.GetRequiredService<DatabaseInitializer>().InitializeAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            provider
                .GetRequiredService<ILogger<TenantHost>>()
                .LogError(
                    ex,
                    "The index of the library {Library} cannot be initialized; search and scan will be unavailable "
                        + "there until it is fixed",
                    tenant.Name
                );
        }
    }

    /// <summary>
    /// What the whole server shares with each library (registered in the application, handed as instances):
    /// agents/docs/architecture/tenants.md.
    /// </summary>
    private static void AddServerServices(ServiceCollection services, IServiceProvider application)
    {
        services.AddSingleton(application.GetRequiredService<SettingsStore>());
        services.AddSingleton(application.GetRequiredService<SettingLayers>());
        services.AddSingleton(application.GetRequiredService<FfmpegLimits>());
        services.AddSingleton(application.GetRequiredService<VideoStreams>());
        services.AddSingleton(
            application.GetRequiredService<Otools.Net.Sfe.Core.Files.Compression.Catalogs.ArchiveBuildGate>()
        );
        // File management moves the folder rules, quick links, home folders and recent files of what it renames (the
        // accounts' database).
        services.AddSingleton(application.GetRequiredService<FolderRuleService>());
        services.AddSingleton(application.GetRequiredService<QuickLinkService>());
        services.AddSingleton(application.GetRequiredService<HomeFolderService>());
        services.AddSingleton(application.GetRequiredService<FolderOrderService>());
        services.AddSingleton(application.GetRequiredService<RecentFileService>());
        // ... and ends or moves the public shares of what it deletes or renames.
        services.AddSingleton(application.GetRequiredService<Core.Access.Sharing.PublicShareTargets>());
        // The favourites of deleted accounts leave each library's index (FavouriteCleanupWorker).
        services.AddSingleton(application.GetRequiredService<AccessService>());
        services.AddSingleton(application.GetRequiredService<AccessChanges>());
        // The index of connections' files: the connections, their gates and what SFE changes in them.
        services.AddSingleton(application.GetRequiredService<Core.Connections.Indexing.ConnectionIndexSources>());
        // The connections' cache: one for the server, whatever library previews their files.
        services.AddSingleton(application.GetRequiredService<Core.Connections.Previews.ConnectionThumbnailStore>());
        services.AddSingleton(application.GetRequiredService<Core.Connections.Previews.ConnectionContentCache>());
        services.AddSingleton(application.GetRequiredService<Core.Connections.Previews.RemoteThumbnailBatches>());
        // What happens in the library, told to the server's webhooks.
        services.AddSingleton(application.GetRequiredService<Core.Webhooks.WebhookTriggers>());
        // The storage limits of the home folders: each library counts its own, the server keeps them.
        var quotas = application.GetRequiredService<Core.Access.Quotas.StorageQuotas>();
        services.AddSingleton(quotas);
        services.AddSingleton<Core.Files.Quotas.IQuotaBook>(quotas);
        services.AddSingleton(application.GetRequiredService<Core.Access.Quotas.QuotaTimings>());
    }

    /// <summary>
    /// What a library changes in the configuration: nothing for the first one (the configuration's own library); the
    /// root, the index's connection string and the cache folder for the others.
    /// </summary>
    internal static Dictionary<string, string?> Overrides(
        TenantInfo tenant,
        IConfiguration configuration,
        string contentRootPath
    )
    {
        if (tenant.IsDefault)
            return [];

        var section = configuration.GetSection(SfeOptions.SectionName);
        var cache = section.GetSection(nameof(SfeOptions.Thumbnails)).Get<ThumbnailOptions>()?.CacheDirectory
            ?? new ThumbnailOptions().CacheDirectory;
        return new Dictionary<string, string?>
        {
            [$"{SfeOptions.SectionName}:{nameof(SfeOptions.Root)}"] = tenant.Root,
            [$"ConnectionStrings:{ServiceCollectionExtensions.ConnectionStringName}"] = tenant.ConnectionString
                ?? ConnectionString(tenant.Slug, configuration, contentRootPath),
            [$"{SfeOptions.SectionName}:{nameof(SfeOptions.Thumbnails)}:{nameof(ThumbnailOptions.CacheDirectory)}"] =
                Path.Combine(cache, "tenants", tenant.Slug),
        };
    }

    /// <summary>A library's thumbnail cache folder (full path), as its services see it, without starting it.</summary>
    public static string CacheDirectory(TenantInfo tenant, IConfiguration configuration, string contentRootPath)
    {
        var key = $"{SfeOptions.SectionName}:{nameof(SfeOptions.Thumbnails)}:{nameof(ThumbnailOptions.CacheDirectory)}";
        var cache = Overrides(tenant, configuration, contentRootPath).GetValueOrDefault(key) ?? configuration[key];
        if (string.IsNullOrWhiteSpace(cache))
            cache = new ThumbnailOptions().CacheDirectory;
        return ThumbnailOptions.ResolveCacheDirectory(cache, contentRootPath);
    }

    /// <summary>
    /// The index of a new library: <c>Sfe:Tenants:ConnectionString</c> with its slug, else next to the first library's
    /// (SQLite: <c>tenants/{slug}.db</c> beside its file; SQL Server: the same server, database
    /// <c>{database}_{slug}</c>).
    /// </summary>
    public static string ConnectionString(string slug, IConfiguration configuration, string contentRootPath)
    {
        var section = configuration.GetSection(SfeOptions.SectionName);
        if (
            section.GetSection(nameof(SfeOptions.Tenants)).Get<TenantOptions>()?.ConnectionString is
            { Length: > 0 } template
        )
        {
            return template.Replace("{tenant}", slug, StringComparison.OrdinalIgnoreCase);
        }

        var main = configuration.GetConnectionString(ServiceCollectionExtensions.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ServiceCollectionExtensions.ConnectionStringName}' is not configured."
            );
        var provider = section.GetSection(nameof(SfeOptions.Database)).Get<DatabaseOptions>()?.Provider
            ?? DatabaseProvider.SqlServer;
        if (provider == DatabaseProvider.Sqlite)
        {
            var sqlite = new SqliteConnectionStringBuilder(SfeDatabase.PrepareSqlite(main, contentRootPath));
            var folder = Path.GetDirectoryName(sqlite.DataSource) is { Length: > 0 } directory
                ? directory
                : contentRootPath;
            sqlite.DataSource = Path.Combine(folder, "tenants", slug + ".db");
            return sqlite.ToString();
        }

        if (provider == DatabaseProvider.Postgres)
        {
            var postgres = new NpgsqlConnectionStringBuilder(main);
            postgres.Database = $"{(string.IsNullOrEmpty(postgres.Database) ? "sfe" : postgres.Database)}_{slug}";
            return postgres.ToString();
        }

        var sql = new SqlConnectionStringBuilder(main);
        sql.InitialCatalog = $"{(string.IsNullOrEmpty(sql.InitialCatalog) ? "SFE" : sql.InitialCatalog)}_{slug}";
        return sql.ToString();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        foreach (var worker in _workers)
        {
            try
            {
                await worker.StopAsync(timeout.Token);
            }
            catch (OperationCanceledException) { }
        }

        await Services.DisposeAsync();
    }
}
