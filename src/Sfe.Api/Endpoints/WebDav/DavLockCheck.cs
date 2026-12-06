using Otools.Net.Sfe.Api.Security.BearerAccess;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// What every WebDAV write passes before its method (agents/docs/features/webdav-server.md, §4): the <c>If</c>
/// header, when sent, must hold (else 412; unreadable 400), and each lock on what the write changes needs its token in
/// <c>If</c>, sent by the lock's own account (else 423 naming the lock's root). What a write changes: the item's
/// content (PUT over a file, PROPPATCH), its folder's members too when it adds or removes one (a new item, DELETE,
/// MOVE at both ends, COPY at its destination), and everything below an item removed or replaced.
/// </summary>
internal static class DavLockCheck
{
    /// <summary>The write may go on; else it was answered.</summary>
    public static async Task<bool> PassesAsync(DavRequest request)
    {
        var context = request.Context;
        var header = context.Request.Headers["If"].ToString();
        var lists = header.Length == 0 ? [] : DavIfHeader.Parse(header);
        if (lists is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status400BadRequest, "The If header is not valid.");
            return false;
        }
        var state = new DavLockState(request);
        if (lists.Count > 0 && !lists.Any(state.Holds))
        {
            await NotMetAsync(context);
            return false;
        }
        var submitted = state.Submitted(lists);
        var missing = Guarded(request, state).FirstOrDefault(held => !submitted.Contains(held.Token));
        if (missing is null)
            return true;
        await LockedAsync(request, missing);
        return false;
    }

    /// <summary>412: a lock token or ETag the client named is not (or no longer) there.</summary>
    public static Task NotMetAsync(HttpContext context) =>
        DavAnswers.TextAsync(
            context,
            StatusCodes.Status412PreconditionFailed,
            "The lock or the version of the file that your app named is not here, or no longer: the lock may have "
                + "ended, or the file may have changed."
        );

    /// <summary>The locks the request's write must hold the tokens of.</summary>
    private static IEnumerable<DavLock> Guarded(DavRequest request, DavLockState state)
    {
        var target = DavLockPaths.Of(request.Segments);
        var method = request.Method;
        if (DavMethods.Is(method, DavMethods.Proppatch))
            return state.Content(target);
        if (HttpMethods.IsPut(method))
            return state.Exists(request.Segments) ? state.Content(target) : state.Member(target);
        if (DavMethods.Is(method, DavMethods.Mkcol))
            return state.Member(target);
        var removed = HttpMethods.IsDelete(method) || DavMethods.Is(method, DavMethods.Move);
        var source = removed ? state.Removed(target) : [];
        if (HttpMethods.IsDelete(method))
            return source;
        var (destination, _) = DavDestination.Of(request.Context, request.Space.Tenant.Slug);
        return destination is null ? source : source.Concat(state.Removed(DavLockPaths.Of(destination)));
    }

    /// <summary>423 with <c>lock-token-submitted</c> naming the lock's root; logged at debug.</summary>
    private static async Task LockedAsync(DavRequest request, DavLock held)
    {
        var context = request.Context;
        request.Services.Logger.LogDebug(
            "WebDAV {Method} by {User} refused in the space {Space}: {Path} is locked",
            request.Method,
            BearerTokens.Describe(context, request.Space.State.User?.UserName),
            request.Space.Tenant.Slug,
            held.Path
        );
        var href = DavLockState.RootHref(request, held);
        context.Response.StatusCode = StatusCodes.Status423Locked;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.WriteAsync(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><d:error xmlns:d=\"DAV:\"><d:lock-token-submitted><d:href>"
                + System.Security.SecurityElement.Escape(href)
                + "</d:href></d:lock-token-submitted></d:error>",
            context.RequestAborted
        );
    }
}
