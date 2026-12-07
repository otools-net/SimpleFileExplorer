using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Backup;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Dropbox;
using Otools.Net.Sfe.Core.Connections.Ftp;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Rules;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Upgrades;

namespace Otools.Net.Sfe.Core;

/// <summary>
/// The services of the whole server (<see cref="AddSfeAccess"/>): accounts, rights, libraries, connections,
/// settings by level and the server's log. Each library's own services are
/// <see cref="ServiceCollectionExtensions.AddSfeCore"/>.
/// </summary>
public static class AccessServiceCollectionExtensions
{
    /// <summary>
    /// Accounts, groups, rights and libraries: one set for the whole server, in the database of
    /// <c>ConnectionStrings:Sfe</c> (<see cref="AccessDbContext"/>).
    /// </summary>
    public static IServiceCollection AddSfeAccess(
        this IServiceCollection services,
        IConfiguration configuration,
        string? contentRootPath = null
    )
    {
        ServiceCollectionExtensions.AddLegacyLogCategories(services);
        var section = configuration.GetSection(SfeOptions.SectionName);
        var root = contentRootPath ?? Directory.GetCurrentDirectory();
        var codePath = AddSetupCode(services, section, root);
        services.AddOptions<SecurityOptions>().Bind(section.GetSection(nameof(SfeOptions.Security)));
        services.AddOptions<RightOptions>().Bind(section.GetSection(nameof(SfeOptions.Rights)));
        services.AddOptions<TenantOptions>().Bind(section.GetSection(nameof(SfeOptions.Tenants)));
        services.AddOptions<BackupOptions>().Bind(section.GetSection(nameof(SfeOptions.Backup)));

        var provider = section.GetSection(nameof(SfeOptions.Database)).Get<DatabaseOptions>()?.Provider
            ?? DatabaseProvider.SqlServer;
        var connectionString = ServiceCollectionExtensions.ConnectionStringOf(configuration, provider, contentRootPath);
        services.AddDbContextFactory<AccessDbContext>(options =>
            SfeDatabase.Configure(options, provider, connectionString, AccessDbContext.MigrationsHistoryTable)
        );

        AddAccounts(services, codePath);
        AddConnections(services, section, codePath, root);
        AddMail(services, codePath, root);
        AddSingleSignOn(services, codePath);
        AddWebhooks(services);
        // Storage limits of the home folders (agents/docs/features/quotas.md), handed to each space.
        services.TryAddSingleton(Access.Quotas.QuotaTimings.Default);
        services.AddSingleton<Access.Quotas.StorageQuotas>();
        // The version the install belongs to (read before anything else at start-up), and its backups.
        services.AddSingleton<InstalledVersion>();
        services.AddSingleton<BackupWriter>();

        // Settings by level: the server's settings file, the libraries' and users' rows.
        ServiceCollectionExtensions.AddSettingsStore(services, section.Get<SfeOptions>() ?? new SfeOptions(), root);
        services.AddSingleton<SettingRows>();
        services.AddSingleton<SettingLayers>();
        // The logo and sign-in picture, beside the settings file (agents/docs/features/branding.md).
        services.AddSingleton<Branding.BrandingImages>();

        AddServerLog(services, section, root);
        return services;
    }

    /// <summary>
    /// The setup code's options and, without a configured code, the one the server made itself (written at start-up
    /// when needed).
    /// </summary>
    /// <returns>The setup code file's full path: the recovery codes and the providers' secrets go beside it.</returns>
    private static string AddSetupCode(IServiceCollection services, IConfigurationSection section, string root)
    {
        services.AddOptions<SetupOptions>().Bind(section.GetSection(nameof(SfeOptions.Setup)));
        var codeFile = section.GetSection(nameof(SfeOptions.Setup)).Get<SetupOptions>()?.CodeFile
            is { Length: > 0 } file
            ? file
            : new SetupOptions().CodeFile;
        var codePath = Path.GetFullPath(LibraryPaths.ExpandHome(codeFile), root);
        services.AddSingleton(sp => new GeneratedSetupCode(
            codePath,
            sp.GetRequiredService<ILogger<GeneratedSetupCode>>()
        ));
        services.AddSingleton<IPostConfigureOptions<SetupOptions>>(sp => sp.GetRequiredService<GeneratedSetupCode>());
        services.AddSingleton<IOptionsChangeTokenSource<SetupOptions>>(sp =>
            sp.GetRequiredService<GeneratedSetupCode>()
        );
        return codePath;
    }

    /// <summary>Accounts, groups, rights, sign-in, setup, recovery, quick links, folder rules, access tokens.</summary>
    private static void AddAccounts(IServiceCollection services, string codePath)
    {
        services.AddSingleton<AccessChanges>();
        services.AddSingleton<AccessDatabaseInitializer>();
        services.AddSingleton<AccessService>();
        services.AddSingleton<ShareLinkStore>();
        services.AddSingleton<Access.Sharing.PublicShareViews>();
        services.AddSingleton<Access.Sharing.PublicShareStore>();
        services.AddSingleton<Access.Sharing.PublicShareQueries>();
        services.AddSingleton<Access.Sharing.PublicShareCounts>();
        services.AddSingleton<Access.Sharing.PublicShareTargets>();
        services.AddSingleton<Access.Sharing.PublicShareGuests>();
        services.AddSingleton<Access.Sharing.DropNews>();
        services.AddSingleton<SessionStore>();
        services.AddSingleton<SecondSteps>();
        services.AddSingleton<Access.Passkeys.PasskeyStore>();
        services.AddSingleton<SecondStepWays>();
        services.AddSingleton<RightsEvaluator>();
        services.AddSingleton<IUserDirectory, LocalUserDirectory>();
        services.AddSingleton<SignInService>();
        services.AddSingleton<SetupService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ResetCodes>();
        // Its codes are kept beside the setup code (a service has no console to show them in).
        services.AddSingleton(sp => new AccountRecovery(
            sp.GetRequiredService<IDbContextFactory<AccessDbContext>>(),
            sp.GetRequiredService<AccessService>(),
            sp.GetRequiredService<ResetCodes>(),
            Path.Combine(Path.GetDirectoryName(codePath)!, "recovery-code.txt"),
            sp.GetRequiredService<ILogger<AccountRecovery>>()
        ));
        services.AddSingleton<QuickLinkService>();
        services.AddSingleton<HomeFolderService>();
        services.AddSingleton<FolderOrderService>();
        services.AddSingleton<RecentFileService>();
        services.AddSingleton<FolderRuleService>();
        services.AddSingleton<AccessTokens>();
        services.AddSingleton<GettingStarted>();
    }

    /// <summary>
    /// Sending e-mail (agents/docs/features/mail.md): the transports, the settings of the server level read at each
    /// message, the queue the Api's worker sends from, and the SMTP password typed on the administration page, kept
    /// beside the setup code and protected by the Api's keys (<see cref="IMailPasswordProtector"/>, AddSfeSecurity).
    /// </summary>
    private static void AddMail(IServiceCollection services, string codePath, string root)
    {
        services.AddSingleton(sp => new MailPassword(
            Path.Combine(Path.GetDirectoryName(codePath)!, "mail", "smtp-password.txt"),
            sp.GetRequiredService<IMailPasswordProtector>()
        ));
        services.AddSingleton<IMailSender, SmtpMailSender>();
        services.AddSingleton(new FolderMailSender(root));
        services.AddSingleton<IMailSender>(sp => sp.GetRequiredService<FolderMailSender>());
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new MailSending(
            () => sp.GetRequiredService<SettingLayers>().ServerLevel().Mail,
            sp.GetServices<IMailSender>(),
            sp.GetRequiredService<TimeProvider>()
        ));
        services.AddSingleton<MailQueue>();
        services.AddSingleton<EmailConfirmations>();
        services.AddSingleton<MailResets>();
    }

    /// <summary>
    /// Signing in with an OpenID Connect provider (agents/docs/features/single-sign-on.md): its calls, the flow, the
    /// accounts it signs in as, and the client secret typed on the System page, kept beside the setup code and
    /// protected by the Api's keys (<see cref="IClientSecretProtector"/>, AddSfeSecurity).
    /// </summary>
    private static void AddSingleSignOn(IServiceCollection services, string codePath)
    {
        services.AddSingleton(sp => new ClientSecret(
            Path.Combine(Path.GetDirectoryName(codePath)!, "sso", "client-secret.txt"),
            sp.GetRequiredService<IClientSecretProtector>()
        ));
        services.AddSingleton<OidcClient>();
        services.AddSingleton<OidcSignIns>();
        services.AddSingleton<SingleSignOnAccounts>();
    }

    /// <summary>
    /// Webhooks (agents/docs/features/webhooks.md): the spaces' webhooks, the messages written for them and sent by
    /// the Api's worker through the connections' outbound door; their secrets protected by the Api's keys
    /// (<see cref="ICredentialProtector"/>, AddSfeSecurity).
    /// </summary>
    private static void AddWebhooks(IServiceCollection services)
    {
        services.TryAddSingleton(_ => new OutboundPolicy());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(Webhooks.WebhookTimings.Default);
        services.AddSingleton<Webhooks.WebhookStore>();
        services.AddSingleton<Webhooks.WebhookOutbox>();
        services.AddSingleton<Webhooks.WebhookSender>();
        services.AddSingleton<Webhooks.WebhookDispatcher>();
        services.AddSingleton<Webhooks.WebhookTriggers>();
    }

    /// <summary>
    /// Connections to other storage, for the whole server: providers, credentials, sign-ins, listings, uploads, the
    /// changes told to every library, and the connections' cache.
    /// </summary>
    private static void AddConnections(
        IServiceCollection services,
        IConfigurationSection section,
        string codePath,
        string root
    )
    {
        // Connections to other storage: the kinds registered (IConnectionProvider) and the door their calls leave by.
        services.TryAddSingleton(_ => new OutboundPolicy());
        services.AddSingleton<ConnectionProviders>();
        // The secrets of the providers' apps typed on the settings page, beside the setup code.
        services.AddSingleton(new ProviderSecrets(Path.Combine(Path.GetDirectoryName(codePath)!, "connections")));
        services.AddSingleton<IConnectionProvider, DropboxProvider>();
        services.AddSingleton<IConnectionProvider, GoogleDriveProvider>();
        // The parts of uploads to storages taking a file in one request (WebDAV), beside the setup code.
        services.AddSingleton(
            new SpooledUploads(Path.Combine(Path.GetDirectoryName(codePath)!, SpooledUploads.FolderName))
        );
        services.AddSingleton<IConnectionProvider, WebDavProvider>();
        services.AddSingleton<IConnectionProvider, NextcloudProvider>();
        services.AddSingleton<ISftpConnector, SftpConnector>();
        services.AddSingleton<IConnectionProvider, SftpProvider>();
        services.AddSingleton<IFtpConnector, FtpConnector>();
        services.AddSingleton<IConnectionProvider, FtpProvider>();
        services.AddSingleton<IConnectionProvider, S3Provider>();
        // Their credentials are protected by the Api's keys (ICredentialProtector, AddSfeSecurity).
        services.AddSingleton<ConnectionService>();
        services.AddSingleton<ConnectionSharing>();
        services.AddSingleton<ConnectionRuleService>();
        services.AddSingleton<ConnectionAccess>();
        services.AddSingleton<ConnectionPolicies>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PendingSignIns>();
        services.AddSingleton<ConnectionSignInFlow>();
        services.AddSingleton<RemoteListings>();
        services.AddSingleton<ConnectionGates>();
        services.AddSingleton<RemoteReadOnlyFolders>();
        services.AddSingleton<Transfers.TransferCalls>();
        // Unfinished uploads into connections, kept across restarts beside the setup code (sessions protected).
        services.AddSingleton(sp => new RemoteUploadRecords(
            Path.Combine(Path.GetDirectoryName(codePath)!, RemoteUploadRecords.FolderName),
            sp.GetRequiredService<ICredentialProtector>(),
            sp.GetRequiredService<ILogger<RemoteUploads>>()
        ));
        services.AddSingleton<RemoteUploads>();
        // What SFE changes in connections, told to every library's index of them and to the change feeds.
        services.AddSingleton<ConnectionChanges>();
        services.AddSingleton<Connections.Indexing.ConnectionIndexSources>();
        AddConnectionCache(services, section, root);
    }

    /// <summary>
    /// The server's log: every logger's entries (also the libraries', TenantHost), in the database and daily files.
    /// </summary>
    private static void AddServerLog(IServiceCollection services, IConfigurationSection section, string root)
    {
        var logsDirectory = section.GetSection(nameof(SfeOptions.Logs)).Get<LogOptions>()?.Directory
            is { Length: > 0 } logs
            ? logs
            : new LogOptions().Directory;
        logsDirectory = Path.GetFullPath(LibraryPaths.ExpandHome(logsDirectory), root);
        services.AddSingleton<AuditLogProvider>();
        services.AddSingleton<ILoggerProvider>(sp => sp.GetRequiredService<AuditLogProvider>());
        services.AddSingleton(sp => new AuditLogService(
            sp.GetRequiredService<AuditLogProvider>(),
            sp.GetRequiredService<IDbContextFactory<AccessDbContext>>(),
            sp.GetRequiredService<SettingLayers>(),
            logsDirectory,
            sp.GetRequiredService<ILogger<AuditLogService>>()
        ));
    }

    /// <summary>
    /// The connections' cache (agents/docs/features/connection-previews.md): one for the server, in
    /// <c>{Thumbnails:CacheDirectory}/connections</c> of the configuration (not a library's own cache folder).
    /// </summary>
    private static void AddConnectionCache(IServiceCollection services, IConfigurationSection section, string root)
    {
        var cache = section.GetSection(nameof(SfeOptions.Thumbnails)).Get<ThumbnailOptions>()?.CacheDirectory
            is { Length: > 0 } configured
            ? configured
            : new ThumbnailOptions().CacheDirectory;
        var folder = Path.Combine(ThumbnailOptions.ResolveCacheDirectory(cache, root), "connections");
        services.AddSingleton(sp => new Connections.Previews.ConnectionCacheStore(
            folder,
            sp.GetRequiredService<SettingLayers>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<Connections.Previews.ConnectionCacheStore>>()
        ));
        services.AddSingleton<Connections.Previews.ConnectionThumbnailStore>();
        services.AddSingleton<Connections.Previews.ConnectionContentCache>();
        services.AddSingleton<Connections.Previews.RemoteThumbnailBatches>();
    }
}
