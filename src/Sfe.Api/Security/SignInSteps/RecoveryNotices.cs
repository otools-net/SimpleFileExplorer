using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// How often asks for an account's recovery reach the log (audit B4): <c>POST session/recovery</c> is anonymous, so
/// anyone can repeat it. A new code is always logged (and shown in the console); asking again for a code already
/// shown is logged at most once per <see cref="Interval"/> per name, and asks for names that get no code at most once
/// per interval in all, with how many were left out. Kept in memory: a time per server administrator's name (the
/// only names that get a code) and one for the rest.
/// </summary>
public sealed class RecoveryNotices(TimeProvider clock)
{
    /// <summary>The log hears of repeats at most this often.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _repeats = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _othersLock = new();
    private DateTimeOffset _othersLogged = DateTimeOffset.MinValue;
    private int _othersLeftOut;

    /// <summary>Whether an ask for <paramref name="userName"/>'s code, already shown, is logged now.</summary>
    public bool LogRepeat(string userName)
    {
        var now = clock.GetUtcNow();
        var logged = false;
        _repeats.AddOrUpdate(
            userName,
            _ =>
            {
                logged = true;
                return now;
            },
            (_, last) =>
            {
                logged = now - last >= Interval;
                return logged ? now : last;
            }
        );
        return logged;
    }

    /// <summary>A new code for <paramref name="userName"/>: logged always, its repeats counted from now.</summary>
    public void NewCode(string userName) => _repeats[userName] = clock.GetUtcNow();

    /// <summary>
    /// Whether an ask for a name that gets no code is logged now: then how many such asks were left out since the
    /// last line; null when this one is left out.
    /// </summary>
    public int? LogOther()
    {
        var now = clock.GetUtcNow();
        lock (_othersLock)
        {
            if (now - _othersLogged < Interval)
            {
                _othersLeftOut++;
                return null;
            }

            var leftOut = _othersLeftOut;
            _othersLogged = now;
            _othersLeftOut = 0;
            return leftOut;
        }
    }
}
