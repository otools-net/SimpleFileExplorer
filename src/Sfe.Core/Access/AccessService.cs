using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// Libraries (tenants), accounts and groups. Checks what keeps the server usable (a name per account, a last
/// administrator, the built-in groups) but not who asks: the Api decides that from the caller's rights.
/// </summary>
public sealed partial class AccessService(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessChanges changes,
    IOptionsMonitor<SecurityOptions> security
)
{
    /// <summary>The address name of the first library.</summary>
    public const string DefaultTenantSlug = "library";

    /// <summary>The longest display name of an account, or name of a space.</summary>
    public const int MaxNameLength = 200;

    private readonly NewPasswords _newPasswords = new(security);
    private readonly ConcurrentDictionary<int, (long Version, SessionUser? User)> _sessions = new();
    private readonly ConcurrentDictionary<int, (long Version, bool Administrator)> _administrators = new();
    private (long Version, IReadOnlyList<TenantInfo> Tenants)? _tenants;

    /// <summary>The shortest password of an account (<see cref="PasswordRules.MinimumFor"/>).</summary>
    public int MinimumPasswordLength(bool administrator) => _newPasswords.MinimumLength(administrator);

    internal static string? UserNameError(string userName)
    {
        if (userName.Length == 0)
            return "An account needs a name.";
        if (userName.Length > AccessDbContext.MaxUserNameLength)
            return $"Account names can have at most {AccessDbContext.MaxUserNameLength} characters.";
        return userName.Any(char.IsControl) ? "Account names cannot contain control characters." : null;
    }

    private static string? DisplayNameError(string? displayName) =>
        displayName is { Length: > MaxNameLength }
            ? $"The display name can have at most {MaxNameLength} characters."
            : null;

    private static string? KindError(UserInput input) =>
        input.Kind == UserKind.Guest && input.IsServerAdmin
            ? "A guest account cannot be a server administrator."
            : null;

    private static bool IsLocal(UserAccount user) => user.Source == UserAccount.LocalSource;

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// Replaces the account's groups among those <paramref name="tenantScope"/> covers; an error for a group outside
    /// it.
    /// </summary>
    private static async Task<string?> ReplaceGroupsAsync(
        AccessDbContext db,
        UserAccount user,
        IReadOnlyList<int> groupIds,
        int? tenantScope,
        CancellationToken cancellationToken
    )
    {
        var wanted = groupIds.Distinct().ToList();
        var groups = await db.Groups.Where(g => wanted.Contains(g.Id)).ToListAsync(cancellationToken);
        if (groups.Count != wanted.Count)
            return "A group no longer exists: reload the page.";
        if (tenantScope is { } scope && groups.Any(g => g.TenantId != scope))
            return "Groups of other spaces can only be changed by a server administrator.";

        user.Groups.RemoveAll(m =>
            !wanted.Contains(m.GroupId) && (tenantScope is null || m.Group?.TenantId == tenantScope)
        );
        foreach (var group in groups.Where(g => user.Groups.All(m => m.GroupId != g.Id)))
        {
            user.Groups.Add(
                new GroupMember
                {
                    GroupId = group.Id,
                    Group = group,
                    User = user,
                }
            );
        }

        return null;
    }

    private static TenantInfo ToInfo(Tenant t) =>
        new(
            t.Id,
            t.Slug,
            t.Name,
            t.GuestAccess,
            t.IsDefault,
            t.Disabled,
            t.Root,
            t.DisabledRights.Select(r => r.Right).Order(StringComparer.Ordinal).ToList(),
            t.ConnectionString
        );

    private UserInfo ToInfo(UserAccount u) =>
        new(
            u.Id,
            u.UserName,
            u.DisplayName,
            u.Source,
            u.Kind,
            u.IsServerAdmin,
            u.Disabled,
            u.LockedUntil > DateTime.UtcNow,
            u.Created,
            u.LastSignIn,
            u.Groups.Where(m => m.Group is not null)
                .Select(m => new MembershipInfo(m.Group!.TenantId, m.GroupId, m.Group.Name))
                .ToList(),
            u.Email,
            u.EmailConfirmed,
            u.PasswordChangeAsked,
            u.SecondStepAsked
        );

    /// <summary>
    /// A new password asked at the next sign-in (plan 4.1): never of a guest account, which can't change its password
    /// (<c>account.password</c> is not a guest's right) and would be left with nothing it could open.
    /// </summary>
    private static bool AsksPasswordChange(UserInput input) => input.AskPasswordChange && input.Kind != UserKind.Guest;

    private static GroupInfo ToInfo(UserGroup g) =>
        new(
            g.Id,
            g.TenantId,
            g.Name,
            g.BuiltIn,
            g.ExternalName,
            g.Rights.Select(r => r.Right).Order(StringComparer.Ordinal).ToList(),
            g.Members.Select(m => m.UserId).Order().ToList(),
            g.HomeFolder
        );
}
