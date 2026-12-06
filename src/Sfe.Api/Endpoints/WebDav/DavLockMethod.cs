using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// LOCK (RFC 4918, §9.10; agents/docs/features/webdav-server.md, §4): a new write lock on a file or folder (depth 0 or
/// infinity), exclusive or shared, for at most <c>WebDav:LockMinutes</c>; on a name not there, an empty file is made
/// first (Office and Windows lock before they write). Without a body, the lock named in <c>If</c> is refreshed. It
/// needs <c>files.upload</c> where the item is.
/// </summary>
internal static class DavLockMethod
{
    /// <summary>Answers a LOCK.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        if (DepthOf(context) is not { } infinite)
        {
            await DavAnswers.TextAsync(context, 400, "A lock's Depth must be 0 or infinity.");
            return;
        }
        var body = await DavBodies.ReadAsync(context.Request, DavLockInfo.MaxBytes, request.Aborted);
        if (body is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status413PayloadTooLarge, "The request is too large.");
            return;
        }
        if (body.Length == 0)
        {
            await DavLockRefresh.HandleAsync(request);
            return;
        }
        if (DavLockInfo.Parse(body) is not { } info)
        {
            await DavAnswers.TextAsync(context, 400, "The request's XML is not a lock that SFE can take.");
            return;
        }
        if (await DavLockTarget.FindAsync(request) is not { } target)
            return;
        var scope = new DavLockScope(DavLockPaths.Of(request.Segments), infinite && target.IsFolder, info.Exclusive);
        await TakeAsync(request, target, scope, info.Owner);
    }

    private static async Task TakeAsync(DavRequest request, DavLockTarget target, DavLockScope scope, string? owner)
    {
        var locks = request.Context.RequestServices.GetRequiredService<DavLocks>();
        var timeout = DavLockTimeouts.Of(request);
        var holder = new DavLockHolder(request.Space.State.User!.Id, BearerTokens.TokenOf(request.Context)?.Id, owner);
        var candidate = new DavLock("urn:uuid:" + Guid.NewGuid(), scope, holder, timeout, locks.Now + timeout);
        var taken = locks.Take(request.Space.Tenant.Id, candidate);
        if (taken != DavLockTaking.Taken)
        {
            await RefusedAsync(request, taken);
            return;
        }
        var created = false;
        if (target.MustCreate)
        {
            created = await DavLockNull.CreateAsync(request, target.Slot!);
            if (!created)
            {
                locks.Remove(request.Space.Tenant.Id, candidate.Token);
                return;
            }
        }
        await AnswerAsync(request, candidate, created ? StatusCodes.Status201Created : StatusCodes.Status200OK);
    }

    /// <summary>The lock's answer: its token in <c>Lock-Token</c>, and its <c>lockdiscovery</c>.</summary>
    public static async Task AnswerAsync(DavRequest request, DavLock held, int status)
    {
        var context = request.Context;
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/xml; charset=utf-8";
        context.Response.Headers["Lock-Token"] = $"<{held.Token}>";
        var now = context.RequestServices.GetRequiredService<DavLocks>().Now;
        await context.Response.WriteAsync(
            DavLockXml.Discovery(held, DavLockState.RootHref(request, held), now),
            request.Aborted
        );
    }

    private static Task RefusedAsync(DavRequest request, DavLockTaking taken)
    {
        var context = request.Context;
        if (taken == DavLockTaking.Conflict)
            return DavLockXml.ErrorAsync(context, StatusCodes.Status423Locked, "no-conflicting-lock");
        request.Services.Logger.LogSecurityWarning(
            "WebDAV lock refused to {User} from {Address} in the space {Space}: {What} holds as many locks as it may",
            BearerTokens.Describe(context, request.Space.State.User?.UserName),
            context.Connection.RemoteIpAddress,
            request.Space.Tenant.Slug,
            taken == DavLockTaking.AccountFull ? "the account" : "the space"
        );
        return DavAnswers.BusyAsync(
            context,
            taken == DavLockTaking.AccountFull
                ? "Your account holds as many locks in this space as it may. Close some files in your apps first."
                : "This space holds as many locks as it may."
        );
    }

    /// <summary>Depth: infinity (also when not sent) is true, 0 false; anything else null.</summary>
    private static bool? DepthOf(HttpContext context) =>
        context.Request.Headers["Depth"].ToString().Trim().ToLowerInvariant() switch
        {
            "" or "infinity" => true,
            "0" => false,
            _ => null,
        };
}
