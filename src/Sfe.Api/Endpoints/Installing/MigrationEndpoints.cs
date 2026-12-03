using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Upgrades;

namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>
/// The update page (<c>api/migration</c>): what is due, a backup first, the update confirmed with the setup code.
/// </summary>
public static class MigrationEndpoints
{
    /// <summary>
    /// The setup code on <c>GET api/migration</c>: its sender reads the update's log and error as they are.
    /// </summary>
    public const string SetupCodeHeader = "X-SFE-Setup-Code";

    /// <summary>
    /// What a visitor without the setup code learns of an error: its text may name servers, folders, accounts.
    /// </summary>
    public const string ErrorWithoutCode = "The reason is in the server's log.";

    private static readonly Lazy<IReadOnlyList<ChangelogEntry>> Changelog = new(LoadChangelog);

    private const string GetMigrationDescription = """
        While an update is due (`required`, `running`, `failed`), or the install belongs to a later version
        (`newer`), every other route answers 503 `migration-required`. `log` and the text of `error` name
        folders and servers: they are given only with the setup code in the header `X-SFE-Setup-Code` (as the
        update page sends it once typed); without it `log` is empty and `error` only says that there is one.
        `appVersion`, `databaseVersion` and `hosting` are told only while an update is due or the install is
        `newer`, with the setup code, or to a signed-in caller; otherwise `""`, null and `other`.
        """;

    private const string CreateMigrationBackupDescription =
        "Answers the link the browser downloads it from, once. Only while an update is due: afterwards, "
        + "Administration › System.";

    /// <summary>Maps the migration routes (<c>/migration</c>…).</summary>
    public static RouteGroupBuilder MapMigrationEndpoints(this RouteGroupBuilder api)
    {
        var migration = api.MapGroup("/migration").WithTags("Session").SessionOnly();

        migration
            .MapGet("/", GetMigration)
            .AllowAnonymous()
            .WithName("GetMigration")
            .WithSummary(
                "Whether the install waits for its update to this version, with the changes since its version."
            )
            .WithDescription(GetMigrationDescription);

        migration
            .MapPost("/", StartMigrationAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("StartMigration")
            .WithSummary(
                "Starts updating the databases and settings to this version; needs the setup code (Sfe:Setup:Code)."
            )
            .WithDescription(
                "Runs in the background: poll `GET api/migration` until its status is `none` (done) or `failed`."
            );

        migration
            .MapPost("/backup", CreateBackupAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SessionEndpoints.SignInRateLimit)
            .WithName("CreateMigrationBackup")
            .WithSummary(
                "Makes a backup (zip) of the databases and configuration files before the update; needs the setup code."
            )
            .WithDescription(CreateMigrationBackupDescription);

        migration
            .MapGet("/backup/{token}", DownloadBackup)
            .AllowAnonymous()
            .WithName("DownloadMigrationBackup")
            .WithSummary("Downloads a backup made by CreateMigrationBackup (once).");

        return api;
    }

    private static Ok<MigrationInfo> GetMigration(
        HttpContext context,
        MigrationCoordinator migration,
        IOptionsMonitor<SetupOptions> setup,
        GeneratedSetupCode generated,
        [FromHeader(Name = SetupCodeHeader)] string? code = null
    )
    {
        var loggers = context.RequestServices.GetRequiredService<ILoggerFactory>();
        // An update to confirm needs a code: without one in the configuration, the one the server makes itself.
        if (
            migration.Status is MigrationStatus.Required or MigrationStatus.Failed
            && string.IsNullOrWhiteSpace(setup.CurrentValue.Code)
        )
        {
            try
            {
                generated.Ensure();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                loggers
                    .CreateLogger(typeof(MigrationEndpoints))
                    .LogError(
                        ex,
                        "Cannot write the setup code to {Path}: set Sfe:Setup:Code instead",
                        generated.FilePath
                    );
            }
        }

        var options = setup.CurrentValue;
        var detailed = options.HasUsableCode && options.Matches(code);
        var told = detailed || IsDueOrNewer(migration.Status) || context.User.Identity?.IsAuthenticated == true;
        return TypedResults.Ok(Describe(migration, options, detailed, told));
    }

    private static bool IsDueOrNewer(MigrationStatus status) =>
        status
            is MigrationStatus.Required
                or MigrationStatus.Running
                or MigrationStatus.Failed
                or MigrationStatus.Newer;

    private static async Task<Results<Ok<MigrationInfo>, ValidationProblem, ProblemHttpResult>> StartMigrationAsync(
        MigrationCoordinator migration,
        IOptionsMonitor<SetupOptions> setup,
        ILoggerFactory loggers,
        MigrationInput input
    )
    {
        if (CheckCode(setup.CurrentValue, input.Code, loggers) is { } refused)
            return refused;
        if (!await migration.StartAsync())
        {
            return TypedResults.Problem(
                "No update is due, or it is running already.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        return TypedResults.Ok(Describe(migration, setup.CurrentValue, detailed: true, told: true));
    }

    private static async Task<Results<Ok<BackupLink>, ValidationProblem, ProblemHttpResult>> CreateBackupAsync(
        [AsParameters] MigrationBackupServices services,
        MigrationInput input,
        CancellationToken cancellationToken
    )
    {
        var (migration, setup, loggers, backups, downloads) = services;
        if (CheckCode(setup.CurrentValue, input.Code, loggers) is { } refused)
            return refused;
        if (migration.Status is not (MigrationStatus.Required or MigrationStatus.Failed or MigrationStatus.Newer))
        {
            return TypedResults.Problem(
                "No update is waiting: back up from Administration › System.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var archive = await backups.WriteAsync(migration.DatabaseVersion, cancellationToken);
        var token = downloads.Add(archive);
        return TypedResults.Ok(
            new BackupLink(ApiRoutes.Link($"migration/backup/{token}"), archive.FileName, archive.Size)
        );
    }

    private static Results<FileStreamHttpResult, NotFound> DownloadBackup(string token, BackupDownloads downloads) =>
        downloads.Take(token) is { } archive ? BackupFile(archive) : TypedResults.NotFound();

    /// <summary>Streams a backup from its temporary file, which is deleted once sent.</summary>
    internal static FileStreamHttpResult BackupFile(Core.Backup.BackupArchive archive) =>
        TypedResults.File(
            new FileStream(
                archive.Path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                1 << 16,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose
            ),
            "application/zip",
            archive.FileName
        );

    /// <summary>The same code as the setup's: whoever can set it runs the server.</summary>
    private static ValidationProblem? CheckCode(SetupOptions setup, string? code, ILoggerFactory loggers)
    {
        if (!setup.HasUsableCode)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["code"] = ["The server has no setup code: set one in its environment first."],
                }
            );
        }

        if (setup.Matches(code))
            return null;
        loggers.CreateLogger(typeof(MigrationEndpoints)).LogSecurityWarning("Update refused: wrong setup code");
        return TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["code"] = ["This is not the server's setup code."] }
        );
    }

    /// <param name="migration">The update's coordinator.</param>
    /// <param name="setup">The setup settings: where the code comes from.</param>
    /// <param name="detailed">The asker gave the setup code: the log and the error's text are theirs to read.</param>
    /// <param name="told">The asker may learn the versions and the hosting (an update is due, or it gave the
    /// code).</param>
    /// <summary>
    /// The update's state. Without <paramref name="told"/> (a stranger, nothing due), no version nor hosting: a
    /// scanner would learn which servers run a version with a known hole, and on which system.
    /// </summary>
    private static MigrationInfo Describe(MigrationCoordinator migration, SetupOptions setup, bool detailed, bool told)
    {
        var log = detailed ? migration.Log : [];
        var error = detailed || migration.Error is null ? migration.Error : ErrorWithoutCode;
        var code = setup.Code?.Trim();
        var due = migration.Status is MigrationStatus.Required or MigrationStatus.Running or MigrationStatus.Failed;
        var changes = due
            ? Core.Upgrades.Changelog.Between(
                Changelog.Value,
                SemanticVersion.TryParse(migration.DatabaseVersion, out var from) ? from : null,
                MigrationCoordinator.AppVersion
            )
            : [];
        // Where the code is kept tells about the server: only while the update page needs it.
        return new MigrationInfo(
            migration.Status,
            told ? MigrationCoordinator.AppVersion.ToString() : "",
            told ? migration.DatabaseVersion : null,
            changes,
            log,
            error,
            setup.HasUsableCode,
            !string.IsNullOrEmpty(code) && code.Length < SetupOptions.MinimumCodeLength,
            SetupOptions.MinimumCodeLength,
            told ? SetupEndpoints.DetectHosting() : HostingKind.Other,
            setup.CodeIsGenerated,
            setup.CodeIsGenerated && (due || migration.Status == MigrationStatus.Newer) ? setup.CodeFile : null
        );
    }

    /// <summary>
    /// CHANGELOG.md and the earlier major versions' files (changelog/1.x.md...), built into the application
    /// (Sfe.Api.csproj). In no particular order: <see cref="Core.Upgrades.Changelog.Between"/> sorts them.
    /// </summary>
    private static IReadOnlyList<ChangelogEntry> LoadChangelog()
    {
        var assembly = typeof(MigrationEndpoints).Assembly;
        var names = assembly
            .GetManifestResourceNames()
            .Where(n => n == "CHANGELOG.md" || n.StartsWith("changelog/", StringComparison.Ordinal));
        var entries = new List<ChangelogEntry>();
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null)
                continue;
            using var reader = new StreamReader(stream);
            entries.AddRange(Core.Upgrades.Changelog.Parse(reader.ReadToEnd()));
        }
        return entries;
    }
}
