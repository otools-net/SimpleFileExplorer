namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// How webhooks' messages are batched, retried and given up on (agents/docs/features/webhooks.md); tests make them
/// short.
/// </summary>
/// <param name="Quiet">Files added are told once none came for this long…</param>
/// <param name="MaxWait">…or once the first of them waited this long.</param>
/// <param name="Retries">The waits before the second, third… attempt: one attempt more than waits in all.</param>
/// <param name="TurnOffAfter">Attempts failed in a row that turn a webhook off.</param>
/// <param name="Timeout">How long one attempt may take, from connecting to the answer's headers.</param>
public sealed record WebhookTimings(
    TimeSpan Quiet,
    TimeSpan MaxWait,
    IReadOnlyList<TimeSpan> Retries,
    int TurnOffAfter,
    TimeSpan Timeout
)
{
    /// <summary>
    /// 30 s of quiet or 5 minutes for files; retries after 30 s, 2 min, 10 min, 1 h and 4 h (6 attempts over about
    /// 5 hours); off after 15 failures in a row; 15 s per attempt.
    /// </summary>
    public static WebhookTimings Default { get; } =
        new(
            TimeSpan.FromSeconds(30),
            TimeSpan.FromMinutes(5),
            [
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(2),
                TimeSpan.FromMinutes(10),
                TimeSpan.FromHours(1),
                TimeSpan.FromHours(4),
            ],
            15,
            TimeSpan.FromSeconds(15)
        );

    /// <summary>The attempts a message gets at most.</summary>
    public int MaxAttempts => Retries.Count + 1;
}
