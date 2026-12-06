using Microsoft.AspNetCore.Authentication;
using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The network drive (agents/docs/features/webdav-server.md): one route under <c>/dav</c> for every method, outside
/// the API and its OpenAPI document. Each request: the address read (<see cref="DavTarget"/>), the access token
/// (<see cref="DavAuthentication"/>, 401 otherwise), the space from its slug, the right <c>files.webdav</c>, then the
/// path's checks (<see cref="DavPlaces"/>) and the method. Read-only for now: OPTIONS, PROPFIND, GET and HEAD.
/// </summary>
public static partial class DavEndpoints
{
    private const string FolderRules =
        "library.browse to list, files.view and files.download to read, at each path as the rules are now";

    /// <summary>Maps the network drive's route.</summary>
    public static IEndpointConventionBuilder MapDavEndpoints(this IEndpointRouteBuilder app) =>
        app.Map(DavPaths.Base + "/{**path}", HandleAsync)
            // The route checks the access token itself, to answer WebDAV's own 401 (Basic).
            .AllowAnonymous()
            .WithMetadata(new RightMetadata([Rights.WebDav]))
            .FolderScoped(FolderRules)
            .RequireRateLimiting(DavLimits.Dav)
            .NeverRunByPages()
            .ExcludeFromDescription();

    private static async Task HandleAsync(HttpContext context, [AsParameters] DavServices services)
    {
        if (context.User.UserId() is null)
        {
            await context.ChallengeAsync(DavAuthentication.SchemeName);
            return;
        }
        if (DavTarget.Of(context) is not { } target)
        {
            services.Logger.LogSecurityWarning(
                "WebDAV request refused from {Address}: its address names no single file or folder ({Path})",
                context.Connection.RemoteIpAddress,
                Shortened(context.Request.Path.Value)
            );
            await DavAnswers.TextAsync(context, StatusCodes.Status400BadRequest, "This address is not valid.");
            return;
        }
        if (!IsRead(context.Request.Method))
            await DavAnswers.NotAllowedAsync(context);
        else if (target.Slug is not { } slug)
            await RootAsync(context, services);
        else
            await InSpaceAsync(context, services, slug, target.Segments);
    }

    /// <summary>The server's root, <c>/dav/</c>: the spaces the caller may use as a network drive.</summary>
    private static async Task RootAsync(HttpContext context, DavServices services)
    {
        var method = context.Request.Method;
        if (HttpMethods.IsOptions(method))
            DavAnswers.Options(context.Response);
        else if (IsPropfind(method))
            await RootPropfindAsync(context, services);
        else
            await DavAnswers.TextAsync(context, StatusCodes.Status200OK, DavFiles.FolderSentence);
    }

    private static async Task InSpaceAsync(
        HttpContext context,
        DavServices services,
        string slug,
        IReadOnlyList<string> segments
    )
    {
        var space = await services.Spaces.OpenAsync(slug, services.Current, context.RequestAborted);
        if (space is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            return;
        }
        if (!space.State.Has(Rights.WebDav))
        {
            await NoRightAsync(context, services, space);
            return;
        }
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            DavAnswers.Options(context.Response);
            return;
        }
        if (DavPlaces.Find(space, segments, services.ServerFiles) is not { } place)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            return;
        }
        var href = DavHrefs.Of(context).Item(space.Tenant.Slug, segments, place.IsFolder);
        if (IsPropfind(context.Request.Method))
            await PropfindAsync(context, services, new DavFound(space, place, href));
        else
            await DavFiles.GetAsync(context, place);
    }

    private static async Task NoRightAsync(HttpContext context, DavServices services, DavSpace space)
    {
        services.Logger.LogSecurityWarning(
            "WebDAV request refused to {User} from {Address} in the space {Space}: no right {Right} there",
            BearerTokens.Describe(context, space.State.User?.UserName),
            context.Connection.RemoteIpAddress,
            space.Tenant.Slug,
            Rights.WebDav
        );
        await DavAnswers.TextAsync(
            context,
            StatusCodes.Status403Forbidden,
            "Your account may not use this space as a network drive. An administrator of the space can give you "
                + "the right to do so."
        );
    }

    private static bool IsRead(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || IsPropfind(method);

    private static bool IsPropfind(string method) =>
        string.Equals(method, "PROPFIND", StringComparison.OrdinalIgnoreCase);

    private static string? Shortened(string? path) => path is { Length: > 200 } ? path[..200] + "…" : path;
}
