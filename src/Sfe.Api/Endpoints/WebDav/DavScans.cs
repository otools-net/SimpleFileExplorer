namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A write meeting a scan of its folder (agents/docs/features/webdav-server.md, §5): tried again until the scan lets
/// it through, at most <see cref="Wait"/>, since WebDAV clients can't be asked to come back; then answered 503 with
/// <c>Retry-After</c> (most clients try again by themselves).
/// </summary>
internal static class DavScans
{
    /// <summary>How long a write waits for a scan of its folder.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// <paramref name="attempt"/>'s result, tried again while <paramref name="busy"/> says a scan stopped it, up to
    /// <paramref name="wait"/> (<see cref="Wait"/> by default): the last result then.
    /// </summary>
    public static async Task<T> RetryAsync<T>(
        Func<Task<T>> attempt,
        Func<T, bool> busy,
        CancellationToken cancellationToken,
        TimeSpan? wait = null
    )
    {
        var until = DateTime.UtcNow + (wait ?? Wait);
        while (true)
        {
            var result = await attempt();
            if (!busy(result) || DateTime.UtcNow >= until)
                return result;
            await Task.Delay(Step, cancellationToken);
        }
    }

    /// <summary>503: a scan still runs over the place; try again in a minute.</summary>
    public static Task BusyAsync(HttpContext context)
    {
        context.Response.Headers.RetryAfter = "60";
        return DavAnswers.TextAsync(
            context,
            StatusCodes.Status503ServiceUnavailable,
            "A scan is running over this folder. Try again when it has finished."
        );
    }
}
