using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>A session as its account and administrators see it.</summary>
public sealed record SessionInfoRow(string Id, DateTime Created, DateTime LastUsed, string? Address, string? Browser);

/// <summary>
/// The rows of signed-in sessions (<see cref="UserSession"/>, audit B6): made at sign-in, removed at sign-out, by "end
/// this session" and "sign out everywhere", swept once older than the longest session. The API checks them from
/// memory (<c>SessionRows</c>): this store is read only for a session not seen since the server started.
/// </summary>
public sealed class SessionStore(IDbContextFactory<AccessDbContext> dbFactory, TimeProvider clock)
{
    /// <summary>A new session of the account; answers its id.</summary>
    public async Task<string> CreateAsync(
        int userId,
        string? address,
        string? browser,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        // New only for an account that has sessions elsewhere: the first sign-in ever (or after a sweep) is no news.
        var fromNewAddress =
            address is not null
            && await db.Sessions.AnyAsync(s => s.UserId == userId, cancellationToken)
            && !await db.Sessions.AnyAsync(s => s.UserId == userId && s.Address == address, cancellationToken);
        var session = new UserSession
        {
            FromNewAddress = fromNewAddress,
            Id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            UserId = userId,
            Created = now,
            LastUsed = now,
            Address = address is { Length: > 64 } ? address[..64] : address,
            Browser = browser is { Length: > 100 } ? browser[..100] : browser,
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session.Id;
    }

    /// <summary>The account of a session that exists; null when it is gone (ended, swept).</summary>
    public async Task<int?> OwnerAsync(string id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Sessions.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => (int?)s.UserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Writes when a session was last used.</summary>
    public async Task TouchAsync(string id, DateTime when, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .Sessions.Where(s => s.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(row => row.LastUsed, when), cancellationToken);
    }

    /// <summary>Ends one session of the account; false when it has none of that id.</summary>
    public async Task<bool> RemoveAsync(int userId, string id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Sessions.Where(s => s.Id == id && s.UserId == userId).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    /// <summary>
    /// Ends every session of the account but <paramref name="kept"/> (none when null); answers their ids.
    /// </summary>
    public async Task<IReadOnlyList<string>> RemoveAllAsync(
        int userId,
        string? kept,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db
            .Sessions.Where(s => s.UserId == userId && s.Id != kept)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
        await db.Sessions.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        return ids;
    }

    /// <summary>The sessions of an account, the last used first (an account has few: no paging).</summary>
    public async Task<IReadOnlyList<SessionInfoRow>> ListAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Sessions.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.LastUsed)
            .Take(200)
            .Select(s => new SessionInfoRow(s.Id, s.Created, s.LastUsed, s.Address, s.Browser))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The account's sessions signed in from a new address within <paramref name="within"/>, but
    /// <paramref name="except"/> (the asker's own), the newest first, five at most.
    /// </summary>
    public async Task<IReadOnlyList<SessionInfoRow>> NewAddressesAsync(
        int userId,
        string? except,
        TimeSpan within,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var since = clock.GetUtcNow().UtcDateTime - within;
        return await db
            .Sessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.FromNewAddress == true && s.Created > since && s.Id != except)
            .OrderByDescending(s => s.Created)
            .Take(5)
            .Select(s => new SessionInfoRow(s.Id, s.Created, s.LastUsed, s.Address, s.Browser))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Removes the sessions unused for longer than <paramref name="unused"/>; answers their ids.</summary>
    public async Task<IReadOnlyList<string>> SweepAsync(TimeSpan unused, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var limit = clock.GetUtcNow().UtcDateTime - unused;
        var ids = await db.Sessions.Where(s => s.LastUsed < limit).Select(s => s.Id).ToListAsync(cancellationToken);
        await db.Sessions.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        return ids;
    }
}
