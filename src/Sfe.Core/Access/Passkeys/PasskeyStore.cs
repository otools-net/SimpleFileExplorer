using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// The accounts' passkeys (table <c>Passkeys</c>, agents/docs/features/passkeys.md): added once their registration is
/// checked, found by credential at sign-in, renamed and removed by their account. Whether an account has any is kept in
/// memory: the second step's guard asks on every request.
/// </summary>
public sealed class PasskeyStore(IDbContextFactory<AccessDbContext> dbFactory, TimeProvider clock)
{
    /// <summary>Passkeys an account may have.</summary>
    public const int MaxPerAccount = 20;

    /// <summary>The name of a passkey added without one.</summary>
    public const string DefaultName = "Passkey";

    private readonly ConcurrentDictionary<int, bool> _any = new();
    private bool? _anyOnServer;

    /// <summary>Whether the account has a passkey.</summary>
    public async Task<bool> HasAnyAsync(int userId, CancellationToken cancellationToken)
    {
        if (_any.TryGetValue(userId, out var known))
            return known;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var any = await db.Passkeys.AnyAsync(p => p.UserId == userId, cancellationToken);
        _any[userId] = any;
        return any;
    }

    /// <summary>Whether any account has a passkey (the sign-in page offers them then).</summary>
    public async Task<bool> AnyOnServerAsync(CancellationToken cancellationToken)
    {
        if (_anyOnServer is { } known)
            return known;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var any = await db.Passkeys.AnyAsync(cancellationToken);
        _anyOnServer = any;
        return any;
    }

    /// <summary>The account's passkeys, oldest first.</summary>
    public async Task<IReadOnlyList<PasskeyInfo>> ListAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Passkeys.Where(p => p.UserId == userId)
            .OrderBy(p => p.Id)
            .Select(p => new PasskeyInfo(p.Id, p.Name, p.Created, p.LastUsed))
            .ToListAsync(cancellationToken);
    }

    /// <summary>The ids of the account's passkeys and how browsers reach them (to list them to the browser).</summary>
    public async Task<IReadOnlyList<(byte[] Id, string? Transports)>> CredentialsOfAsync(
        int userId,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Passkeys.Where(p => p.UserId == userId)
            .OrderBy(p => p.Id)
            .Select(p => new { p.CredentialId, p.Transports })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => (r.CredentialId, r.Transports))];
    }

    /// <summary>
    /// The id the account's passkeys carry for it: the one its passkeys have, or a new random one for its first.
    /// </summary>
    public async Task<byte[]> UserHandleOfAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var handle = await db
            .Passkeys.Where(p => p.UserId == userId)
            .OrderBy(p => p.Id)
            .Select(p => p.UserHandle)
            .FirstOrDefaultAsync(cancellationToken);
        return handle ?? RandomNumberGenerator.GetBytes(32);
    }

    /// <summary>The passkey of a credential id; null when none has it.</summary>
    public async Task<Passkey?> FindAsync(byte[] credentialId, CancellationToken cancellationToken)
    {
        var key = KeyOf(credentialId);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Passkeys.AsNoTracking().FirstOrDefaultAsync(p => p.Key == key, cancellationToken);
    }

    /// <summary>
    /// Adds a checked passkey to the account; null when its credential is someone's already or the account has
    /// <see cref="MaxPerAccount"/>.
    /// </summary>
    public async Task<PasskeyInfo?> AddAsync(int userId, NewPasskeyRow passkey, CancellationToken cancellationToken)
    {
        var key = KeyOf(passkey.Made.CredentialId);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (
            await db.Passkeys.AnyAsync(p => p.Key == key, cancellationToken)
            || await db.Passkeys.CountAsync(p => p.UserId == userId, cancellationToken) >= MaxPerAccount
        )
        {
            return null;
        }
        var row = new Passkey
        {
            UserId = userId,
            Key = key,
            CredentialId = passkey.Made.CredentialId,
            PublicKey = passkey.Made.PublicKey,
            UserHandle = passkey.UserHandle,
            SignCount = passkey.Made.SignCount,
            Name = CleanName(passkey.Name),
            Aaguid = passkey.Made.Aaguid,
            Transports = passkey.Transports,
            Created = clock.GetUtcNow().UtcDateTime,
        };
        db.Passkeys.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        _any[userId] = true;
        _anyOnServer = true;
        return new PasskeyInfo(row.Id, row.Name, row.Created, null);
    }

    /// <summary>Renames one of the account's passkeys; false when it has no such passkey.</summary>
    public async Task<bool> RenameAsync(int userId, int id, string? name, CancellationToken cancellationToken)
    {
        var clean = CleanName(name);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
                .Passkeys.Where(p => p.UserId == userId && p.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, clean), cancellationToken) > 0;
    }

    /// <summary>Removes one of the account's passkeys; false when it has no such passkey.</summary>
    public async Task<bool> RemoveAsync(int userId, int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var removed = await db
            .Passkeys.Where(p => p.UserId == userId && p.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        Forget(userId);
        return removed > 0;
    }

    /// <summary>Removes every passkey of the account (its second step reset); how many it had.</summary>
    public async Task<int> RemoveAllAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var removed = await db.Passkeys.Where(p => p.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        Forget(userId);
        return removed;
    }

    /// <summary>A passkey signed in: its counter and last use.</summary>
    public async Task UsedAsync(int id, uint signCount, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .Passkeys.Where(p => p.Id == id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.SignCount, (long)signCount).SetProperty(p => p.LastUsed, now),
                cancellationToken
            );
    }

    /// <summary>
    /// A name as kept: trimmed, without control characters, cut; <see cref="DefaultName"/> when empty.
    /// </summary>
    public static string CleanName(string? name)
    {
        var clean = new string([.. (name ?? string.Empty).Where(c => !char.IsControl(c))]).Trim();
        if (clean.Length > Passkey.MaxNameLength)
            clean = clean[..Passkey.MaxNameLength].TrimEnd();
        return clean.Length == 0 ? DefaultName : clean;
    }

    /// <summary>The key a credential id is found by: SHA-256, hexadecimal, lower case.</summary>
    public static string KeyOf(byte[] credentialId) => Convert.ToHexStringLower(SHA256.HashData(credentialId));

    /// <summary>Asks the database again (a passkey removed, or an account's all).</summary>
    private void Forget(int userId)
    {
        _any.TryRemove(userId, out _);
        _anyOnServer = null;
    }
}
