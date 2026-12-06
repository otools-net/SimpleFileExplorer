namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A LOCK without a body (RFC 4918, §9.10.2): the lock that its <c>If</c> header names, held by the request's account
/// and covering its address, lasts again from now (with the <c>Timeout</c> asked, at most <c>WebDav:LockMinutes</c>).
/// </summary>
internal static class DavLockRefresh
{
    /// <summary>Answers a refresh.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        var header = context.Request.Headers["If"].ToString();
        var lists = header.Length == 0 ? null : DavIfHeader.Parse(header);
        if (lists is null)
        {
            await DavAnswers.TextAsync(
                context,
                StatusCodes.Status400BadRequest,
                "A lock is renewed by naming its token in the If header."
            );
            return;
        }
        var locks = context.RequestServices.GetRequiredService<DavLocks>();
        var space = request.Space.Tenant.Id;
        var path = DavLockPaths.Of(request.Segments);
        var held = lists
            .SelectMany(list => list.Conditions)
            .Where(condition => !condition.Not && condition.LockToken is not null)
            .Select(condition => locks.Find(space, condition.LockToken!))
            .FirstOrDefault(found =>
                found is not null && found.Holder.Account == request.Space.State.User?.Id && found.Covers(path)
            );
        if (held is null)
        {
            await DavLockCheck.NotMetAsync(context);
            return;
        }
        var refreshed = locks.Refresh(space, held.Token, DavLockTimeouts.Of(request)) ?? held;
        await DavLockMethod.AnswerAsync(request, refreshed, StatusCodes.Status200OK);
    }
}
