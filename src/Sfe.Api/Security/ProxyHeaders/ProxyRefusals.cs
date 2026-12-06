using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// The proxy's persons refused lately (no account, disabled, a server administrator): for <see cref="Lifetime"/>, or
/// until an account changes (<see cref="AccessChanges"/>), their requests go on without a session and without the
/// accounts being read, and the refusal is logged once. Memory only, <see cref="MaxEntries"/> at most.
/// </summary>
public sealed class ProxyRefusals(AccessChanges changes, TimeProvider clock, ILogger<ProxyRefusals> logger)
{
    /// <summary>How long a refusal holds before the accounts are read again.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    /// <summary>The most refusals kept; past it they are all forgotten.</summary>
    public const int MaxEntries = 1000;

    private readonly ConcurrentDictionary<string, (DateTimeOffset Until, long Version)> _refused = new(
        StringComparer.Ordinal
    );

    /// <summary>Whether <paramref name="person"/> was refused lately, with the accounts as they are now.</summary>
    public bool IsRefused(ProxyPerson person) =>
        _refused.TryGetValue(person.Key, out var refusal)
        && refusal.Until > clock.GetUtcNow()
        && refusal.Version == changes.Version;

    /// <summary>Notes and logs a refusal of <paramref name="person"/>.</summary>
    public void Refuse(ProxyPerson person, string? address, string why)
    {
        if (_refused.Count >= MaxEntries)
            _refused.Clear();
        _refused[person.Key] = (clock.GetUtcNow() + Lifetime, changes.Version);
        logger.LogSecurityWarning("Proxy sign-in refused for {Name} from {Address}: {Why}", person.Name, address, why);
    }
}
