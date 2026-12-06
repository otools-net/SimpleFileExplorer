using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.SigningIn;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// The SFE account a provider's person signs in as (agents/docs/features/single-sign-on.md §5): the one linked to it
/// (<see cref="ExternalLogin"/>), else the one account with the same confirmed address when linking is allowed and the
/// provider verified it (never a server administrator), else a new one when creating is allowed. At each sign-in an
/// <c>oidc</c> account's name and address follow the provider's, and with a groups claim the mapped groups follow it.
/// </summary>
public sealed class SingleSignOnAccounts(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessService accounts,
    AccessChanges changes,
    TimeProvider clock,
    ILogger<SingleSignOnAccounts> logger
)
{
    /// <summary>Names tried after the person's own when it is taken (<c>ann-2</c>… <c>ann-20</c>).</summary>
    public const int MaxNameSuffix = 20;

    /// <summary>The account <paramref name="identity"/> signs in as, made or linked when needed.</summary>
    /// <exception cref="SingleSignOnException">No account, a disabled one, or a link refused.</exception>
    public async Task<SessionUser> SignInAsync(
        OidcIdentity identity,
        SingleSignOnOptions options,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var key = KeyOf(identity.Issuer, identity.Subject);
        var login = await db.ExternalLogins.FirstOrDefaultAsync(l => l.Key == key, cancellationToken);
        var user = login is null
            ? await LinkAsync(db, identity, options, cancellationToken)
                ?? await CreateAsync(db, identity, key, options, cancellationToken)
            : await WithGroups(db).FirstAsync(u => u.Id == login.UserId, cancellationToken);
        if (user.Disabled)
            throw new SingleSignOnException(SingleSignOnError.Disabled, $"The account {user.UserName} is disabled.");

        await FollowProviderAsync(db, user, identity, options, cancellationToken);
        // A new account gets its id first: the link names it.
        if (user.Id == 0)
            await db.SaveChangesAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        login ??= db
            .ExternalLogins.Add(
                new ExternalLogin
                {
                    UserId = user.Id,
                    Key = key,
                    Issuer = identity.Issuer,
                    Subject = identity.Subject,
                    Created = now,
                }
            )
            .Entity;
        login.LastUsed = now;
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();

        await accounts.RecordSignInAsync(user.Id, cancellationToken);
        return await accounts.GetSessionUserAsync(user.Id, cancellationToken)
            ?? throw new SingleSignOnException(SingleSignOnError.NoAccount, "The account was removed meanwhile.");
    }

    /// <summary>The link's key: SHA-256 of the issuer and the subject, hex.</summary>
    public static string KeyOf(string issuer, string subject) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(issuer + "\n" + subject)));

    /// <summary>
    /// The one account with the person's address, confirmed in SFE, when linking is allowed and the provider verified
    /// the address; null to go on (creating). Refused outright for an address two accounts share, a server
    /// administrator, or an account already linked to another person of this provider.
    /// </summary>
    private async Task<UserAccount?> LinkAsync(
        AccessDbContext db,
        OidcIdentity identity,
        SingleSignOnOptions options,
        CancellationToken cancellationToken
    )
    {
        if (!options.LinkByEmail || identity.Email is not { } email)
            return null;
        if (!identity.EmailVerified)
        {
            logger.LogSecurityWarning(
                "Single sign-on: {Subject} of the provider was not linked by address: the provider didn't verify it",
                identity.Subject
            );
            return null;
        }

        var lower = email.ToLowerInvariant();
        var matches = await WithGroups(db)
            .Where(u => u.Email != null && u.Email.ToLower() == lower && u.EmailConfirmed != null)
            .OrderBy(u => u.Id)
            .Take(2)
            .ToListAsync(cancellationToken);
        if (matches.Count == 0)
            return null;
        var match = matches[0];
        var refusal =
            matches.Count > 1 ? "several accounts have that address"
            : match.IsServerAdmin ? $"{match.UserName} is a server administrator"
            : await db.ExternalLogins.AnyAsync(
                l => l.UserId == match.Id && l.Issuer == identity.Issuer,
                cancellationToken
            )
                ? $"{match.UserName} is linked to another account of the provider"
            : null;
        if (refusal is not null)
            throw new SingleSignOnException(SingleSignOnError.NoAccount, $"Not linked by address: {refusal}.");

        logger.LogSecurityWarning(
            "Single sign-on: {Subject} of the provider linked to the account {User} by its confirmed address",
            identity.Subject,
            match.UserName
        );
        return match;
    }

    /// <summary>A new account for the person, when creating is allowed.</summary>
    private async Task<UserAccount> CreateAsync(
        AccessDbContext db,
        OidcIdentity identity,
        string key,
        SingleSignOnOptions options,
        CancellationToken cancellationToken
    )
    {
        if (!options.CreateAccounts)
        {
            throw new SingleSignOnException(
                SingleSignOnError.NoAccount,
                $"{identity.Subject} of the provider has no account, and none is created at sign-in."
            );
        }
        var name = await FreeNameAsync(db, BaseNameOf(identity), cancellationToken)
            ?? throw new SingleSignOnException(SingleSignOnError.NoAccount, "Every name tried is taken.");
        var user = new UserAccount
        {
            UserName = name,
            Source = ExternalLogin.OpenIdSource,
            ExternalId = key,
            SecurityStamp = PasswordHashing.NewStamp(),
            Created = clock.GetUtcNow().UtcDateTime,
        };
        db.Users.Add(user);
        logger.LogSecurityWarning(
            "Single sign-on: the account {User} was created for {Subject} of the provider",
            name,
            identity.Subject
        );
        return user;
    }

    /// <summary>
    /// What follows the provider at each sign-in: an <c>oidc</c> account's display name and address; with a groups
    /// claim, every account's mapped groups.
    /// </summary>
    private static async Task FollowProviderAsync(
        AccessDbContext db,
        UserAccount user,
        OidcIdentity identity,
        SingleSignOnOptions options,
        CancellationToken cancellationToken
    )
    {
        if (user.Source == ExternalLogin.OpenIdSource)
        {
            user.DisplayName = identity.DisplayName is { Length: <= 200 } shown ? shown : user.DisplayName;
            var email = identity.Email is { } address && MailAddresses.IsAddress(address) ? address : null;
            if (!string.Equals(user.Email, email, StringComparison.Ordinal))
                user.Email = email;
            user.EmailConfirmed =
                email is not null && identity.EmailVerified ? user.EmailConfirmed ?? DateTime.UtcNow : null;
        }
        if (!string.IsNullOrEmpty(options.GroupsClaim))
            await DirectoryGroups.SyncAsync(db, user, identity.Groups, cancellationToken);
    }

    /// <summary>
    /// The name a new account is given: the provider's user name, else the address's start, else "user".
    /// </summary>
    internal static string BaseNameOf(OidcIdentity identity)
    {
        var name = identity.UserName ?? identity.Email?.Split('@')[0] ?? "user";
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0)
            name = "user";
        return name.Length > AccessDbContext.MaxUserNameLength - 3
            ? name[..(AccessDbContext.MaxUserNameLength - 3)]
            : name;
    }

    /// <summary><paramref name="name"/>, or with the first free suffix; null when all are taken.</summary>
    private static async Task<string?> FreeNameAsync(
        AccessDbContext db,
        string name,
        CancellationToken cancellationToken
    )
    {
        // Compared by the column's own rule (names ignore case on every database): no LIKE on PostgreSQL's collation.
        var candidates = new[] { name }
            .Concat(Enumerable.Range(2, MaxNameSuffix - 1).Select(n => $"{name}-{n}"))
            .ToList();
        var taken = await db
            .Users.Where(u => candidates.Contains(u.UserName))
            .Select(u => u.UserName)
            .ToListAsync(cancellationToken);
        return candidates.FirstOrDefault(candidate => !taken.Contains(candidate, StringComparer.OrdinalIgnoreCase));
    }

    private static IQueryable<UserAccount> WithGroups(AccessDbContext db) =>
        db.Users.Include(u => u.Groups).ThenInclude(m => m.Group);
}
