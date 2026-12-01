using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>A second step being set up: the secret as people type it, and the address of its QR code.</summary>
public sealed record SecondStepSetup(string Secret, string Address);

/// <summary>What a code typed at the second step was.</summary>
public enum SecondStepCheck
{
    /// <summary>Wrong, already used, or no second step to check.</summary>
    Wrong,

    /// <summary>The authenticator's code of now.</summary>
    Code,

    /// <summary>One of the recovery codes, now used up.</summary>
    RecoveryCode,
}

/// <summary>
/// Accounts' second steps at sign-in (audit B3, plan 5.3, <see cref="SecondStep"/>): set up (a secret, shown once as
/// text and QR code), confirmed by a code (then ten recovery codes, shown once), checked at sign-in (each code once,
/// each recovery code once), turned off. Its secrets need the server's keys: a backup restored without them loses the
/// second steps, and the way back is an administrator turning it off, or the console's recovery.
/// </summary>
public sealed class SecondSteps(
    IDbContextFactory<AccessDbContext> dbFactory,
    ISecondStepProtector protector,
    TimeProvider clock
)
{
    public const string Issuer = "SFE";
    public const int RecoveryCodeCount = 10;

    /// <summary>Who has one on, once asked: the guard of <c>RequireSecondStep</c> asks on every request.</summary>
    private readonly ConcurrentDictionary<int, bool> _on = new();

    /// <summary>Whether the account's second step is on (confirmed).</summary>
    public async Task<bool> IsOnAsync(int userId, CancellationToken cancellationToken)
    {
        if (_on.TryGetValue(userId, out var known))
            return known;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var on = await db.SecondSteps.AnyAsync(s => s.UserId == userId && s.Confirmed != null, cancellationToken);
        _on[userId] = on;
        return on;
    }

    /// <summary>How many enabled local administrators have no second step on (the exposure check).</summary>
    public async Task<int> AdministratorsWithoutAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Users.Where(u => !u.Disabled && u.Source == UserAccount.LocalSource)
            .Where(u =>
                u.IsServerAdmin
                || db.GroupMembers.Any(m => m.UserId == u.Id && m.Group!.BuiltIn == BuiltInGroup.Administrators)
            )
            .CountAsync(u => !db.SecondSteps.Any(s => s.UserId == u.Id && s.Confirmed != null), cancellationToken);
    }

    /// <summary>
    /// Starts setting one up (a new secret, replacing one not confirmed); null when one is on already.
    /// </summary>
    public async Task<SecondStepSetup?> BeginAsync(int userId, string userName, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.SecondSteps.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (row?.Confirmed is not null)
            return null;
        var secret = Totp.NewSecret();
        if (row is null)
        {
            row = new SecondStep { UserId = userId };
            db.SecondSteps.Add(row);
        }
        row.Secret = protector.Protect(secret);
        row.Created = clock.GetUtcNow().UtcDateTime;
        row.LastStep = null;
        row.RecoveryCodes = string.Empty;
        await db.SaveChangesAsync(cancellationToken);
        return new SecondStepSetup(Base32.Encode(secret), Totp.Address(secret, Issuer, userName));
    }

    /// <summary>
    /// Confirms the one being set up with a code of the app: answers the recovery codes (shown once, only their hashes
    /// kept); null when the code is wrong or nothing is being set up.
    /// </summary>
    public async Task<IReadOnlyList<string>?> ConfirmAsync(
        int userId,
        string? code,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.SecondSteps.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (row is null || row.Confirmed is not null || protector.Unprotect(row.Secret) is not { } secret)
            return null;
        if (Totp.Match(secret, code, clock.GetUtcNow(), row.LastStep) is not { } step)
            return null;
        var codes = Enumerable.Range(0, RecoveryCodeCount).Select(_ => NewRecoveryCode()).ToList();
        row.LastStep = step;
        row.Confirmed = clock.GetUtcNow().UtcDateTime;
        row.RecoveryCodes = string.Join(',', codes.Select(Hash));
        await db.SaveChangesAsync(cancellationToken);
        _on[userId] = true;
        return codes;
    }

    /// <summary>
    /// Checks a code typed at sign-in: the app's (each time step once), or a recovery code (each once).
    /// </summary>
    public async Task<SecondStepCheck> CheckAsync(int userId, string? code, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.SecondSteps.FirstOrDefaultAsync(
            s => s.UserId == userId && s.Confirmed != null,
            cancellationToken
        );
        if (row is null)
            return SecondStepCheck.Wrong;
        if (
            protector.Unprotect(row.Secret) is { } secret
            && Totp.Match(secret, code, clock.GetUtcNow(), row.LastStep) is { } step
        )
        {
            row.LastStep = step;
            await db.SaveChangesAsync(cancellationToken);
            return SecondStepCheck.Code;
        }

        var hashes = row.RecoveryCodes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        var typed = Hash(NormalizeRecoveryCode(code));
        var index = hashes.FindIndex(h =>
            CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(h), Encoding.ASCII.GetBytes(typed))
        );
        if (index < 0)
            return SecondStepCheck.Wrong;
        hashes.RemoveAt(index);
        row.RecoveryCodes = string.Join(',', hashes);
        await db.SaveChangesAsync(cancellationToken);
        return SecondStepCheck.RecoveryCode;
    }

    /// <summary>How many recovery codes the account has left; null without a second step.</summary>
    public async Task<int?> RecoveryCodesLeftAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var codes = await db
            .SecondSteps.Where(s => s.UserId == userId && s.Confirmed != null)
            .Select(s => s.RecoveryCodes)
            .FirstOrDefaultAsync(cancellationToken);
        return codes?.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    /// <summary>Turns it off (or drops one being set up); false when there was none.</summary>
    public async Task<bool> TurnOffAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        _on[userId] = false;
        return await db.SecondSteps.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    /// <summary>
    /// Ten characters of a 31-letter alphabet without look-alikes (about 50 bits), shown as <c>xxxxx-xxxxx</c>.
    /// </summary>
    private static string NewRecoveryCode()
    {
        const string Letters = "abcdefghjkmnpqrstuvwxyz23456789";
        var code = RandomNumberGenerator.GetString(Letters, 10);
        return $"{code[..5]}-{code[5..]}";
    }

    private static string NormalizeRecoveryCode(string? code)
    {
        var bare = new string(
            (code ?? string.Empty).Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant).ToArray()
        );
        return bare.Length == 10 ? $"{bare[..5]}-{bare[5..]}" : bare;
    }

    private static string Hash(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
