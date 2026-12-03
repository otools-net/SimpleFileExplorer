using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Access.ServerSetup;

namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>
/// The one-time codes that set an account's password, in memory only: one per account and <see cref="ResetKind"/>,
/// the same one until it expires (others asking again can't replace the code its owner is reading), used once.
/// Nothing lasting: a restart forgets them, and they are asked for again.
/// </summary>
public sealed class ResetCodes(TimeProvider clock)
{
    private readonly ConcurrentDictionary<(ResetKind Kind, int UserId), ResetCode> _codes = new();

    /// <summary>
    /// The pending code of <paramref name="kind"/> for the account, made when it has none (or the one it has expired,
    /// or was tied to another <paramref name="stamp"/>).
    /// </summary>
    /// <returns>The code, and whether it was just made.</returns>
    public (ResetCode Code, bool New) Issue(
        ResetKind kind,
        int userId,
        string userName,
        TimeSpan lifetime,
        string? stamp = null
    )
    {
        if (Pending(kind, userId, stamp) is { } pending)
            return (pending, false);
        var code = new ResetCode(
            kind,
            userId,
            userName,
            GeneratedSetupCode.Generate(),
            clock.GetUtcNow().UtcDateTime + lifetime,
            stamp
        );
        _codes[(kind, userId)] = code;
        return (code, true);
    }

    /// <summary>
    /// The account's code of <paramref name="kind"/> when <paramref name="typed"/> is it, still working and tied to
    /// <paramref name="stamp"/> (when it was tied to one); null otherwise. Not used up: <see cref="Use"/> does that
    /// once what the code allows has worked.
    /// </summary>
    public ResetCode? Check(ResetKind kind, int userId, string? typed, string? stamp = null) =>
        Pending(kind, userId, stamp) is { } pending
        && PasswordHashing.SameSecret(GeneratedSetupCode.Normalize(typed), GeneratedSetupCode.Normalize(pending.Code))
            ? pending
            : null;

    /// <summary>Uses <paramref name="code"/> up; false when it already was (two requests at once).</summary>
    public bool Use(ResetCode code) => _codes.TryRemove(new((code.Kind, code.UserId), code));

    /// <summary>The codes of <paramref name="kind"/> still working.</summary>
    public IReadOnlyList<ResetCode> Working(ResetKind kind)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return [.. _codes.Values.Where(c => c.Kind == kind && c.Expires > now)];
    }

    private ResetCode? Pending(ResetKind kind, int userId, string? stamp) =>
        _codes.TryGetValue((kind, userId), out var code)
        && code.Expires > clock.GetUtcNow().UtcDateTime
        && (code.Stamp is null || code.Stamp == stamp)
            ? code
            : null;
}
