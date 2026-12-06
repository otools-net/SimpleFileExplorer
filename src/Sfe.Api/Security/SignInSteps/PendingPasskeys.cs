using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// The challenges of passkey ceremonies (WebAuthn §13.4.3), kept on the server only: random (32 bytes), used once
/// (taken by the first answer naming them, whatever its outcome), forgotten after <see cref="Lifetime"/>, tied to the
/// browser or session that asked; at most <see cref="MaxPending"/> wait at once. A restart forgets them: the person
/// tries again.
/// </summary>
public sealed class PendingPasskeys(TimeProvider clock)
{
    /// <summary>How long a challenge works (the browser's timeout is the same).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>At most this many wait at once.</summary>
    public const int MaxPending = 1000;

    private readonly ConcurrentDictionary<string, PendingPasskey> _byChallenge = new(StringComparer.Ordinal);

    /// <summary>A new challenge; null when too many are waiting.</summary>
    public PendingPasskey? Issue(
        PasskeyCeremony ceremony,
        PasskeyParty party,
        int? userId,
        string binding,
        byte[]? userHandle = null
    )
    {
        Sweep();
        if (_byChallenge.Count >= MaxPending)
            return null;
        var challenge = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var expires = clock.GetUtcNow() + Lifetime;
        var pending = new PendingPasskey(challenge, ceremony, party, userId, binding, expires, userHandle);
        _byChallenge[challenge] = pending;
        return pending;
    }

    /// <summary>
    /// The challenge's ceremony, removed, when it is for <paramref name="ceremony"/> and <paramref name="binding"/>
    /// and still in time; null otherwise.
    /// </summary>
    public PendingPasskey? Take(string? challenge, PasskeyCeremony ceremony, string? binding)
    {
        if (string.IsNullOrEmpty(challenge) || !_byChallenge.TryRemove(challenge, out var pending))
            return null;
        var mine =
            pending.Ceremony == ceremony
            && binding is not null
            && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(pending.Binding),
                System.Text.Encoding.UTF8.GetBytes(binding)
            );
        return mine && pending.Expires > clock.GetUtcNow() ? pending : null;
    }

    /// <summary>Challenges waiting now.</summary>
    public int Count => _byChallenge.Count;

    private void Sweep()
    {
        var now = clock.GetUtcNow();
        foreach (var (challenge, pending) in _byChallenge)
        {
            if (pending.Expires <= now)
                _byChallenge.TryRemove(challenge, out _);
        }
    }
}
