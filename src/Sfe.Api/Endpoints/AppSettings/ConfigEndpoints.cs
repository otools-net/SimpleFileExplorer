using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Editing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Core.Streaming;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// The client's configuration (<c>GET api/config</c>): what the session may do, and the settings the web client reads.
/// </summary>
public static class ConfigEndpoints
{
    /// <summary>Maps the config routes (<c>/config</c>…).</summary>
    public static RouteGroupBuilder MapConfigEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/config", GetConfigAsync)
            .RequireRight(Rights.Browse)
            .WithName("GetConfig")
            .WithTags("Config")
            .WithSummary("Settings the web client needs, with the session's own preferences and rights.");

        return api;
    }

    private static async Task<Ok<ClientConfig>> GetConfigAsync(
        [AsParameters] ConfigServices services,
        CancellationToken cancellationToken
    )
    {
        var paths = services.Paths;
        var state = await services.Current.GetAsync();
        var server = services.Options.CurrentValue;
        // The library's settings with the user's own preferences over them.
        var settings = await services.Preferences.GetEffectiveAsync(
            state.Tenant?.Id,
            state.User?.Id,
            cancellationToken
        );
        var tenants = await ReachableTenantsAsync(services, state, cancellationToken);
        return TypedResults.Ok(
            new ClientConfig(
                paths.RootName,
                DataServerUrl.Normalize(server.DataServer),
                settings.Browse.DefaultPageSize,
                settings.Search.DefaultPageSize,
                new ClientFeatures(services.Thumbnails.IsAvailable, services.Trickplay.IsAvailable),
                TagColors.All,
                TagService.MaxFilesPerChange,
                server.Thumbnails.LargeImageKilobytes * 1024L,
                settings.Player.SeekSeconds,
                settings.Player.Loop,
                settings.Trickplay.HoverPreview,
                Math.Clamp(settings.Browse.FolderPictures, 0, LibraryBrowser.MaxFolderPictures),
                server.Search.Explain,
                Math.Clamp(settings.Search.HistorySize, 0, SettingsService.MaxSearchHistory),
                settings.Thumbnails.SingleViewOriginals,
                settings.Thumbnails.AnimatedHover,
                settings.Browse.ShowResolution,
                settings.Browse.ShowDuration,
                ResolutionMarkOf(settings.Browse, server.Browse),
                server.Browse.CopyPaths && state.Has(Rights.CopyPaths) ? paths.Root : null,
                ExternalPlayerOf(state, server.Player),
                settings.Appearance.Theme,
                AppVersion.Version,
                AppVersion.Commit,
                state.Access.Rights.Order(StringComparer.Ordinal).ToList(),
                AccountOf(state),
                state.Tenant is { } tenant ? new SessionTenant(tenant.Id, tenant.Slug, tenant.Name) : null,
                tenants,
                EditorOf(state, server.Editor),
                StreamingOf(state, services.Streamer),
                FilesOf(state, settings.Files),
                settings.Reading,
                settings.FileTypes.Text,
                ServerModes.InEffect(services.Configuration),
                settings.Player.Flash && state.Has(Rights.ViewFiles),
                state.Has(Rights.ViewFiles)
                    ? new ArchivesConfig(Math.Max(0, server.Files.Archives.MaxCompressedTarMegabytes))
                    : null,
                ConnectionsOf(state, server.Connections, services.Connections),
                TokensOf(state, services.Tokens),
                settings.Browse.LiveChanges,
                settings.Browse.StartPage,
                settings.Browse.Dashboard,
                SharesOf(state, server.Shares, services.Configuration)
            )
        );
    }

    /// <summary>The spaces the session's account may open.</summary>
    private static async Task<List<SessionTenant>> ReachableTenantsAsync(
        ConfigServices services,
        AccessState state,
        CancellationToken cancellationToken
    )
    {
        var tenants = await services.Accounts.GetCachedTenantsAsync(cancellationToken);
        var reachable = state.User is { } account
            ? await services.Rights.GetTenantIdsAsync(account.Id, cancellationToken)
            : [];
        return tenants
            .Where(t => reachable.Contains(t.Id))
            .Select(t => new SessionTenant(t.Id, t.Slug, t.Name))
            .ToList();
    }

    /// <summary>The sizes over which pictures and videos are marked, when the marks are on.</summary>
    private static ResolutionThresholds? ResolutionMarkOf(BrowseSettings settings, BrowseOptions server)
    {
        if (!settings.ResolutionMark)
            return null;
        return new ResolutionThresholds(
            Math.Clamp(server.ImageHighResolutionPixels, 1, SettingsService.MaxHighResolutionPixels),
            Math.Clamp(server.VideoHighResolutionPixels, 1, SettingsService.MaxHighResolutionPixels)
        );
    }

    /// <summary>The external player set on the server, for a session that may use it.</summary>
    private static ExternalPlayer? ExternalPlayerOf(AccessState state, PlayerOptions player)
    {
        if (
            player.ExternalUrl is not { } url
            || !PlayerOptions.IsAllowedExternalUrl(url)
            || !state.Has(Rights.ExternalPlayer)
        )
        {
            return null;
        }

        var name = string.IsNullOrWhiteSpace(player.ExternalName) ? "external player" : player.ExternalName;
        return new ExternalPlayer(name, url);
    }

    private static SessionAccount? AccountOf(AccessState state)
    {
        if (state.User is not { } user)
            return null;
        return new SessionAccount(
            user.Id,
            user.UserName,
            user.DisplayName,
            user.Kind,
            user.IsServerAdmin,
            user.IsLocal
        );
    }

    /// <summary>Where the picture editor saves and at what quality, for a session that may edit pictures.</summary>
    private static EditorConfig? EditorOf(AccessState state, EditorOptions editor)
    {
        if (!state.Has(Rights.EditImages))
            return null;
        return new EditorConfig(
            LibraryPaths.NormalizeRelative(editor.OutputFolder?.Trim()) ?? string.Empty,
            Math.Clamp(editor.Quality, EditedImages.MinQuality, 100)
        );
    }

    /// <summary>Whether videos are converted while played, for a session that may play them.</summary>
    private static StreamingConfig? StreamingOf(AccessState state, VideoStreamer streamer)
    {
        if (!streamer.IsAvailable || !state.Has(Rights.Stream) || !state.Has(Rights.ViewFiles))
            return null;
        return new StreamingConfig(streamer.Mode == StreamingMode.Always);
    }

    /// <summary>The trash and uploads, for a session that may delete or upload files, or set them.</summary>
    private static FilesConfig? FilesOf(AccessState state, FileSettings files)
    {
        if (
            !state.Has(Rights.DeleteFiles)
            && !state.Has(Rights.DeletePermanently)
            && !state.Has(Rights.UploadFiles)
            && !state.Has(Rights.FileSettings)
        )
        {
            return null;
        }

        return new FilesConfig(
            files.DeletePermanently,
            Math.Max(0, files.Trash.RetentionDays),
            Math.Max(0, files.Uploads.MaxFileSizeMegabytes),
            Math.Max(1, files.Uploads.KeepUnfinishedHours)
        );
    }

    /// <summary>What the session may know about connections: the levels and the kinds one can be made of.</summary>
    private static ConnectionsConfig? ConnectionsOf(
        AccessState state,
        ConnectionOptions options,
        ConnectionProviders providers
    ) =>
        options.Enabled && ConnectionRightIds.Any(state.Has)
            ? new ConnectionsConfig(
                options.Levels,
                [
                    .. providers
                        .Offered(options)
                        .Select(p => new ConnectionKind(
                            p.Kind,
                            p.Name,
                            p.Icon,
                            p.SignInMethods(options),
                            p.Capabilities
                        )),
                ]
            )
            : null;

    /// <summary>Whether tokens work and their longest life, for a session that may have or manage them.</summary>
    private static AccessTokensConfig? TokensOf(AccessState state, AccessTokens tokens) =>
        state.Has(Rights.OwnTokens) || state.Has(Rights.ManageTokens)
            ? new AccessTokensConfig(tokens.Options.Enabled, tokens.Options.MaxLifetimeDays)
            : null;

    /// <summary>What the space allows of public shares, for a session that may make or manage them.</summary>
    private static SharesConfig? SharesOf(AccessState state, ShareOptions shares, IConfiguration configuration) =>
        state.Has(Rights.Share) || state.Has(Rights.ManageShares)
            ? new SharesConfig(
                shares.Enabled && !ServerModes.IsLocal(configuration),
                Math.Max(0, shares.MaxDays),
                shares.RequirePassword,
                Math.Max(1, shares.MaxItems),
                Math.Max(0, shares.MaxDropMegabytes)
            )
            : null;

    private static readonly string[] ConnectionRightIds =
    [
        Rights.UseConnections,
        Rights.OwnConnections,
        Rights.LibraryConnections,
        Rights.ServerConnections,
    ];
}
