using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// How often one account is mailed a reset code (plan 3.2): anyone may ask for any name, so a mailbox must not be
/// flooded. At most one message <see cref="Spacing"/> apart and <see cref="PerHour"/> an hour per account. Only the
/// names that were mailed are kept, so the table holds at most one entry per account.
/// </summary>
public sealed class PasswordResetLimits(TimeProvider clock)
{
    /// <summary>Time between two codes mailed to one account, at least.</summary>
    public static readonly TimeSpan Spacing = TimeSpan.FromMinutes(1);

    /// <summary>Codes mailed to one account per hour, at most.</summary>
    public const int PerHour = 5;

    private readonly ConcurrentDictionary<string, List<DateTimeOffset>> _sent = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="userName"/> may be mailed now.</summary>
    public bool Allows(string userName)
    {
        if (!_sent.TryGetValue(userName, out var times))
            return true;
        var now = clock.GetUtcNow();
        lock (times)
        {
            times.RemoveAll(t => now - t >= TimeSpan.FromHours(1));
            return times.Count < PerHour && (times.Count == 0 || now - times[^1] >= Spacing);
        }
    }

    /// <summary>Counts a message mailed to <paramref name="userName"/>.</summary>
    public void Sent(string userName)
    {
        var times = _sent.GetOrAdd(userName, _ => []);
        lock (times)
            times.Add(clock.GetUtcNow());
    }
}
