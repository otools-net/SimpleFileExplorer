using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Access.SingleSignOn;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// Sign-ins with the provider waiting for the person to come back, kept on the server only (the PKCE verifier and the
/// nonce never reach the browser). Found by their random state, used once (taken by any callback naming them),
/// forgotten after <see cref="Lifetime"/>; at most <see cref="MaxPending"/> wait at once. A restart forgets them: the
/// person starts again.
/// </summary>
public sealed class PendingSingleSignOns(TimeProvider clock)
{
    /// <summary>How long a sign-in waits for the person.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>At most this many wait at once.</summary>
    public const int MaxPending = 1000;

    private readonly ConcurrentDictionary<string, PendingOidcSignIn> _byState = new(StringComparer.Ordinal);

    /// <summary>When a sign-in started now stops waiting.</summary>
    public DateTimeOffset NewExpiry() => clock.GetUtcNow() + Lifetime;

    /// <returns>False when too many are waiting.</returns>
    public bool Add(PendingOidcSignIn signIn)
    {
        Sweep();
        if (_byState.Count >= MaxPending)
            return false;
        _byState[signIn.State] = signIn;
        return true;
    }

    /// <summary>The sign-in of <paramref name="state"/>, removed; null when unknown or late.</summary>
    public PendingOidcSignIn? Take(string? state)
    {
        if (string.IsNullOrEmpty(state) || !_byState.TryRemove(state, out var signIn))
            return null;
        return signIn.Expires > clock.GetUtcNow() ? signIn : null;
    }

    /// <summary>Sign-ins waiting now.</summary>
    public int Count => _byState.Count;

    private void Sweep()
    {
        var now = clock.GetUtcNow();
        foreach (var (state, signIn) in _byState)
        {
            if (signIn.Expires <= now)
                _byState.TryRemove(state, out _);
        }
    }
}
