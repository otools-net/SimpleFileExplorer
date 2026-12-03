using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>An account changed: its checks, then its new values (see <see cref="AccessService"/>).</summary>
public sealed partial class AccessService
{
    /// <param name="id">The account's id.</param>
    /// <param name="input">The account's new values; null ones keep theirs.</param>
    /// <param name="tenantScope">
    /// A library's own administrator: only the account's groups in that library change, and the server administrator
    /// status stays as it is.
    /// </param>
    /// <param name="cancellationToken">Stops the change.</param>
    public async Task<AccessResult<UserInfo>> UpdateUserAsync(
        int id,
        UserInput input,
        int? tenantScope,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db
            .Users.Include(u => u.Groups)
                .ThenInclude(m => m.Group)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return AccessResult<UserInfo>.Missing();

        var update = new UserUpdate(
            user,
            input,
            input.UserName?.Trim() ?? string.Empty,
            tenantScope is null ? input.IsServerAdmin : user.IsServerAdmin
        );
        if (await UserUpdateErrorAsync(db, update, cancellationToken) is { } error)
            return error;
        if (await LosesLastAdministratorAsync(db, update, cancellationToken))
            return AccessResult<UserInfo>.Conflict("This is the last server administrator: make another one first.");

        Apply(update);
        if (
            input.GroupIds is { } groupIds
            && await ReplaceGroupsAsync(db, user, groupIds, tenantScope, cancellationToken) is { } groupError
        )
        {
            return AccessResult<UserInfo>.Invalid("groupIds", groupError);
        }

        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<UserInfo>.Ok((await GetUserAsync(id, cancellationToken))!);
    }

    /// <summary>
    /// An account and what it is changed to: <paramref name="UserName"/> trimmed, <paramref name="IsServerAdmin"/> as
    /// the caller may set it (a library's administrator leaves it as it is).
    /// </summary>
    private sealed record UserUpdate(UserAccount User, UserInput Input, string UserName, bool IsServerAdmin);

    /// <summary>
    /// The first value of <paramref name="update"/> that can't be taken, by field; null when all can.
    /// </summary>
    private async Task<AccessResult<UserInfo>?> UserUpdateErrorAsync(
        AccessDbContext db,
        UserUpdate update,
        CancellationToken cancellationToken
    )
    {
        var (user, input, userName, isServerAdmin) = update;
        if (UserNameError(userName) is { } nameError)
            return AccessResult<UserInfo>.Invalid("userName", nameError);
        if (
            !string.Equals(userName, user.UserName, StringComparison.Ordinal)
            && await db.Users.AnyAsync(u => u.Id != user.Id && u.UserName == userName, cancellationToken)
        )
        {
            return AccessResult<UserInfo>.Invalid("userName", $"There is already an account named “{userName}”.");
        }

        if (input.Password is not null && !IsLocal(user))
            return AccessResult<UserInfo>.Invalid("password", "Its sign-in directory keeps this account's password.");
        if (await NewPasswordErrorAsync(db, update, cancellationToken) is { } passwordError)
            return AccessResult<UserInfo>.Invalid("password", passwordError);
        if (KindError(input with { IsServerAdmin = isServerAdmin }) is { } kindError)
            return AccessResult<UserInfo>.Invalid("kind", kindError);
        if (DisplayNameError(input.DisplayName) is { } displayError)
            return AccessResult<UserInfo>.Invalid("displayName", displayError);
        if (AccountEmails.Error(input.Email) is { } emailError)
            return AccessResult<UserInfo>.Invalid("email", emailError);
        return null;
    }

    /// <summary>
    /// What is wrong with the new password, for the account's name, status and groups after the change.
    /// </summary>
    private async Task<string?> NewPasswordErrorAsync(
        AccessDbContext db,
        UserUpdate update,
        CancellationToken cancellationToken
    )
    {
        var (user, input, userName, isServerAdmin) = update;
        if (input.Password is null)
            return null;
        var groupIds = input.GroupIds ?? [.. user.Groups.Select(m => m.GroupId)];
        return await _newPasswords.ErrorAsync(
            db,
            new(input.Password, userName, isServerAdmin, groupIds),
            cancellationToken
        );
    }

    /// <summary>Whether the change takes away the last enabled server administrator.</summary>
    private static async Task<bool> LosesLastAdministratorAsync(
        AccessDbContext db,
        UserUpdate update,
        CancellationToken cancellationToken
    )
    {
        var (user, input, _, isServerAdmin) = update;
        var losesAdmin = user.IsServerAdmin && !user.Disabled && (!isServerAdmin || input.Disabled);
        return losesAdmin
            && !await db.Users.AnyAsync(u => u.Id != user.Id && u.IsServerAdmin && !u.Disabled, cancellationToken);
    }

    /// <summary>
    /// The new values written on the account; a new status or password ends its sessions and the links it gave out.
    /// </summary>
    private static void Apply(UserUpdate update)
    {
        var (user, input, userName, isServerAdmin) = update;
        var changesAccess =
            input.Password is not null
            || input.Disabled != user.Disabled
            || isServerAdmin != user.IsServerAdmin
            || input.Kind != user.Kind;
        user.UserName = IsLocal(user) ? userName : user.UserName;
        user.DisplayName = Clean(input.DisplayName);
        AccountEmails.Apply(user, input.Email, DateTime.UtcNow);
        user.Kind = input.Kind;
        user.IsServerAdmin = isServerAdmin;
        user.Disabled = input.Disabled;
        if (input.Password is not null)
        {
            user.PasswordHash = PasswordHashing.Hash(input.Password);
            user.PasswordChangeAsked = AsksPasswordChange(input) ? DateTime.UtcNow : null;
        }
        if (input.Unlock)
        {
            user.FailedSignIns = 0;
            user.LockedUntil = null;
        }

        if (changesAccess)
            user.SecurityStamp = PasswordHashing.NewStamp();
    }
}
