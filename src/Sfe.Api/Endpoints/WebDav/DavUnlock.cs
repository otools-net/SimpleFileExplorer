using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// UNLOCK (RFC 4918, §9.11): removes the lock that <c>Lock-Token</c> names, when it covers the request's address
/// (else 409 <c>lock-token-matches-request-uri</c>) and the request's account holds it (else 403: not even a space
/// administrator removes another account's lock; it ends with its timeout).
/// </summary>
internal static class DavUnlock
{
    /// <summary>Answers an UNLOCK.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        var header = context.Request.Headers["Lock-Token"].ToString().Trim();
        if (header.Length is < 3 or > 1024 || header[0] != '<' || header[^1] != '>')
        {
            await DavAnswers.TextAsync(context, 400, "An unlock names its lock in the Lock-Token header.");
            return;
        }
        var locks = context.RequestServices.GetRequiredService<DavLocks>();
        var space = request.Space.Tenant.Id;
        var held = locks.Find(space, header[1..^1]);
        if (held is null || !held.Covers(DavLockPaths.Of(request.Segments)))
        {
            await DavLockXml.ErrorAsync(context, StatusCodes.Status409Conflict, "lock-token-matches-request-uri");
            return;
        }
        if (held.Holder.Account != request.Space.State.User?.Id)
        {
            await RefuseAsync(request, held);
            return;
        }
        locks.Remove(space, held.Token);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private static Task RefuseAsync(DavRequest request, DavLock held)
    {
        var context = request.Context;
        request.Services.Logger.LogSecurityWarning(
            "WebDAV unlock refused to {User} from {Address} in the space {Space}: the lock of {Path} is another "
                + "account's",
            BearerTokens.Describe(context, request.Space.State.User?.UserName),
            context.Connection.RemoteIpAddress,
            request.Space.Tenant.Slug,
            held.Path
        );
        return DavAnswers.TextAsync(
            context,
            StatusCodes.Status403Forbidden,
            "Another account locked this item, so only that account can unlock it. The lock ends by itself when "
                + "its time is over."
        );
    }
}
