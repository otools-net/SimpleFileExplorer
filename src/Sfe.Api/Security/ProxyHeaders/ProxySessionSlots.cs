using System.Collections.Concurrent;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.SessionCookies;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// The session a proxy's person last got from one address and browser, for <see cref="Lifetime"/>: a client that keeps
/// no cookie (or a page's first requests, sent together) goes on with it instead of opening a session per request, and
/// without its account being looked up again. Memory only, <see cref="MaxSlots"/> at most.
/// </summary>
public sealed class ProxySessionSlots(TimeProvider clock)
{
    /// <summary>How long a slot is used.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>The most slots kept; past it they are all forgotten.</summary>
    public const int MaxSlots = 1000;

    private readonly ConcurrentDictionary<string, Slot> _slots = new(StringComparer.Ordinal);

    /// <summary>A session kept: its account and row, until when.</summary>
    public sealed record Slot(int UserId, string RowId, DateTimeOffset Until);

    /// <summary>The session <paramref name="person"/> got from this request's address and browser lately.</summary>
    public Slot? Find(HttpContext context, ProxyPerson person) =>
        _slots.TryGetValue(KeyOf(context, person), out var slot) && slot.Until > clock.GetUtcNow() ? slot : null;

    /// <summary>Keeps the session just opened for <paramref name="person"/>.</summary>
    public void Keep(HttpContext context, ProxyPerson person, int userId, string rowId)
    {
        if (_slots.Count >= MaxSlots)
            _slots.Clear();
        _slots[KeyOf(context, person)] = new Slot(userId, rowId, clock.GetUtcNow() + Lifetime);
    }

    private static string KeyOf(HttpContext context, ProxyPerson person) =>
        string.Join(
            '\n',
            person.Key,
            AddressKeys.Of(context),
            BrowserNames.Describe(context.Request.Headers.UserAgent.ToString()) ?? ""
        );
}
