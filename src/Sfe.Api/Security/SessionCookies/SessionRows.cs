using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Access.SigningIn;

namespace Otools.Net.Sfe.Api.Security.SessionCookies;

/// <summary>
/// The sessions' rows (<see cref="SessionStore"/>) as the cookie's check sees them (audit B6): from memory on every
/// request, the database read only for a session not seen since the server started, its last use written at most
/// every <see cref="TouchEvery"/>. Kept: one small entry per live session.
/// </summary>
public sealed class SessionRows(SessionStore store, TimeProvider clock)
{
    /// <summary>How often a session's last use reaches the database.</summary>
    public static readonly TimeSpan TouchEvery = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, Entry> _live = new(StringComparer.Ordinal);

    private sealed class Entry(int userId, DateTime touched)
    {
        public int UserId { get; } = userId;
        public DateTime Touched { get; set; } = touched;
    }

    /// <summary>A new session of the account, from this request's address and browser; answers its id.</summary>
    public async Task<string> StartAsync(HttpContext context, int userId)
    {
        var id = await store.CreateAsync(
            userId,
            context.Connection.RemoteIpAddress?.ToString(),
            BrowserNames.Describe(context.Request.Headers.UserAgent.ToString()),
            context.RequestAborted
        );
        _live[id] = new Entry(userId, clock.GetUtcNow().UtcDateTime);
        return id;
    }

    /// <summary>Whether the session still exists for that account; notes its use.</summary>
    public async Task<bool> IsLiveAsync(string id, int userId, CancellationToken cancellationToken)
    {
        if (!_live.TryGetValue(id, out var entry))
        {
            if (await store.OwnerAsync(id, cancellationToken) != userId)
                return false;
            entry = _live.GetOrAdd(id, new Entry(userId, DateTime.MinValue));
        }
        if (entry.UserId != userId)
            return false;

        var now = clock.GetUtcNow().UtcDateTime;
        if (now - entry.Touched >= TouchEvery)
        {
            entry.Touched = now;
            await store.TouchAsync(id, now, cancellationToken);
        }
        return true;
    }

    /// <summary>Ends one session of the account; false when it has none of that id.</summary>
    public async Task<bool> EndAsync(int userId, string id, CancellationToken cancellationToken)
    {
        _live.TryRemove(id, out _);
        return await store.RemoveAsync(userId, id, cancellationToken);
    }

    /// <summary>Ends every session of the account but <paramref name="kept"/>.</summary>
    public async Task EndAllAsync(int userId, string? kept, CancellationToken cancellationToken) =>
        Forget(await store.RemoveAllAsync(userId, kept, cancellationToken));

    /// <summary>Removes the sessions unused for longer than <paramref name="unused"/>.</summary>
    public async Task SweepAsync(TimeSpan unused, CancellationToken cancellationToken) =>
        Forget(await store.SweepAsync(unused, cancellationToken));

    private void Forget(IEnumerable<string> ids)
    {
        foreach (var id in ids)
            _live.TryRemove(id, out _);
    }
}
