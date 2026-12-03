using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// A file's content, and the links that serve it to other players (routes of <see cref="LibraryEndpoints"/>).
/// </summary>
internal static class FileLinkEndpoints
{
    private const string GetImageAnimationDescription = """
        Read from the file's structure, without decoding it. The listings ask before playing the original of an
        image they show through its thumbnail, on hover.
        """;

    private const string CreateFileLinkDescription = """
        The link (`api/files/shared/{token}/{name}`, relative to the app) works for
        `Player:LinkLifetimeMinutes`. It stops working earlier when the account that asked for it changes its
        password, is disabled, or loses the right to view files or use external players.
        """;

    /// <summary>A file's content, and the links that serve it to other players.</summary>
    internal static void MapFileLinks(RouteGroupBuilder api)
    {
        api.MapGet("/files/raw/{**path}", RawAsync)
            .RequireRight(Rights.ViewFiles)
            .NeverRunByPages()
            .FolderScoped("files.view (files.download to download) at the file")
            .WithName("GetFile")
            .WithTags("Library")
            .WithSummary("Streams a file (supports HTTP range requests for media seeking).")
            .WithDescription("`download=true` asks the browser to save it, which needs the right `files.download`.");

        api.MapGet("/files/animated/{**path}", AnimatedAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the file")
            .WithName("GetImageAnimation")
            .WithTags("Library")
            .WithSummary("Whether a picture is animated (GIF, APNG, WebP or AVIF with more than one frame).")
            .WithDescription(GetImageAnimationDescription);

        api.MapPost("/files/links", CreateLinkAsync)
            .RequireRight(Rights.ExternalPlayer)
            .FolderScoped("files.view and files.external at the file")
            .WithName("CreateFileLink")
            .WithTags("Library")
            .WithSummary("A link to a file that works without signing in, for a while: for external players.")
            .WithDescription(CreateFileLinkDescription);

        api.MapGet("/files/shared/{token}/{**name}", SharedAsync)
            .AllowAnonymous()
            .WithMetadata(new RightMetadata([Rights.ExternalPlayer]))
            .NeverRunByPages()
            .FolderScoped("the token's subject: files.view and files.external at the file, as the rules are now")
            .WithName("GetSharedFile")
            .WithTags("Library")
            .WithSummary(
                "Streams the file of a link made by `CreateFileLink` (the token stands for the sign-in; "
                    + "range requests supported)."
            );
    }

    private static async Task<Results<PhysicalFileHttpResult, NotFound, ForbidHttpResult>> RawAsync(
        [AsParameters] LibraryRequest library,
        string path,
        bool download = false
    )
    {
        var (_, paths, current, serverFiles, _, _, context) = library;
        // The server's own files answer as if they weren't there, wherever a link put them.
        if (!paths.TryResolve(path, out var fullPath) || !File.Exists(fullPath) || serverFiles.Contains(fullPath))
            return TypedResults.NotFound();
        var state = await current.GetAsync();
        if (state.Check(paths, path, Rights.ViewFiles) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        if (download && state.Check(paths, path, Rights.Download) != PathVerdict.Allowed)
            return TypedResults.Forbid();

        return LibraryEndpoints.ServeFile(context, fullPath, download);
    }

    private static async Task<Results<Ok<ImageAnimationInfo>, NotFound>> AnimatedAsync(
        [AsParameters] LibraryRequest library,
        string path,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, serverFiles, _, loggerFactory, _) = library;
        if (!paths.TryResolve(path, out var fullPath) || !File.Exists(fullPath) || serverFiles.Contains(fullPath))
            return TypedResults.NotFound();
        if ((await current.GetAsync()).Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return TypedResults.NotFound();

        try
        {
            await using var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite,
                64 * 1024,
                useAsync: false
            );
            return TypedResults.Ok(
                new ImageAnimationInfo(await Task.Run(() => ImageAnimation.IsAnimated(stream), cancellationToken))
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Unreadable now (locked, drive gone): shown as still, the thumbnail stays.
            loggerFactory
                .CreateLogger(typeof(LibraryEndpoints))
                .LogWarning(ex, "Cannot tell whether {Path} is animated", path);
            return TypedResults.Ok(new ImageAnimationInfo(false));
        }
    }

    private static async Task<Results<Ok<FileLink>, NotFound, ForbidHttpResult>> CreateLinkAsync(
        FileLinks links,
        ShareLinkStore shareLinks,
        [AsParameters] LibraryRequest library,
        FileLinkRequest request
    )
    {
        var (_, paths, current, serverFiles, options, _, _) = library;
        var path = LibraryPaths.NormalizeRelative(request.Path);
        if (
            path is null
            || !paths.TryResolve(path, out var fullPath)
            || !File.Exists(fullPath)
            || serverFiles.Contains(fullPath)
        )
        {
            return TypedResults.NotFound();
        }

        var state = await current.GetAsync();
        if (state.Check(paths, path, Rights.ViewFiles) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        if (state.Check(paths, path, Rights.ExternalPlayer) != PathVerdict.Allowed)
            return TypedResults.Forbid();
        var lifetime = TimeSpan.FromMinutes(
            Math.Clamp(options.CurrentValue.Player.LinkLifetimeMinutes, 1, SettingsService.MaxLinkLifetimeMinutes)
        );
        var row = await shareLinks.CreateAsync(
            state.TenantId,
            state.User?.Id,
            path,
            DateTime.UtcNow + lifetime,
            CancellationToken.None
        );
        return TypedResults.Ok(links.Create(state.TenantId, state.User, path, lifetime, row));
    }

    private static async Task<Results<PhysicalFileHttpResult, NotFound, ProblemHttpResult>> SharedAsync(
        [AsParameters] SharedFileServices services,
        string token,
        string name
    )
    {
        var (links, _, rights, tenants, serverFiles, _, context) = services;
        if (links.Read(token) is not { } claims)
            return TypedResults.NotFound();
        if (!await StillGivenAsync(services, claims))
            return LinkEnded();

        var access = await rights.GetAsync(new AccessSubject(claims.Tenant, claims.User), context.RequestAborted);
        if (!access.Has(Rights.ViewFiles) || !access.Has(Rights.ExternalPlayer))
            return LinkEnded();

        var paths = (
            await tenants.GetAsync(claims.Tenant, context.RequestAborted)
        )?.Services.GetRequiredService<LibraryPaths>();
        if (
            paths is null
            || !paths.TryResolve(claims.Path, out var fullPath)
            || !File.Exists(fullPath)
            || serverFiles.Contains(fullPath)
        )
        {
            return TypedResults.NotFound();
        }
        // The folder rules as they are now: a rule made after the link hides the file from it too.
        var subject = new AccessState(null, null, access);
        if (
            subject.Check(paths, claims.Path, Rights.ViewFiles) != PathVerdict.Allowed
            || subject.Check(paths, claims.Path, Rights.ExternalPlayer) != PathVerdict.Allowed
        )
        {
            return LinkEnded();
        }

        return LibraryEndpoints.ServeFile(context, fullPath, download: false);
    }

    /// <summary>Whether the link is still given: not revoked, and its maker's account as it was.</summary>
    private static async Task<bool> StillGivenAsync(SharedFileServices services, FileLinkClaims claims)
    {
        var cancellationToken = services.Context.RequestAborted;
        // Revoked by its maker or an administrator (audit B9); a link made before the rows has no id.
        if (claims.Link is { } row && !await services.ShareLinks.WorksAsync(row, cancellationToken))
            return false;
        // The account as it is now: a new password or a disabled account ends the links it gave out.
        if (claims.User is not { } userId)
            return true;
        var user = await services.Accounts.GetSessionUserAsync(userId, cancellationToken);
        return user is not null && !user.Disabled && user.SecurityStamp == claims.Stamp;
    }

    private static ProblemHttpResult LinkEnded()
    {
        return TypedResults.Problem(
            "This link no longer works: ask for a new one.",
            statusCode: StatusCodes.Status403Forbidden
        );
    }
}
