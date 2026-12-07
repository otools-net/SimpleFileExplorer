using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The accounts: listed, made, deleted, their sessions, passwords, e-mail and second step (see
/// <see cref="AccessService"/>).
/// </summary>
public sealed partial class AccessService
{
    /// <param name="tenantId">Only the accounts with a group in this library; null = every account.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public async Task<IReadOnlyList<UserInfo>> GetUsersAsync(
        int? tenantId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Users.AsNoTracking().Include(u => u.Groups).ThenInclude(m => m.Group).AsQueryable();
        if (tenantId is { } tenant)
            query = query.Where(u => u.Groups.Any(m => m.Group!.TenantId == tenant));
        var users = await query.OrderBy(u => u.UserName).ToListAsync(cancellationToken);
        return users.Select(ToInfo).ToList();
    }

    /// <summary>The account of that id; null when there is none.</summary>
    public async Task<UserInfo?> GetUserAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return
            await db
                .Users.AsNoTracking()
                .Include(u => u.Groups)
                    .ThenInclude(m => m.Group)
                .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
                is { } user
            ? ToInfo(user)
            : null;
    }

    /// <summary>
    /// The account a session or a link was made for, as it is now (cached until the next change of any account):
    /// asked on every request, to end the sessions of disabled accounts and changed passwords at once.
    /// </summary>
    public async Task<SessionUser?> GetSessionUserAsync(int id, CancellationToken cancellationToken = default)
    {
        var version = changes.Version;
        if (_sessions.TryGetValue(id, out var cached) && cached.Version == version)
            return cached.User;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db
            .Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new SessionUser(
                u.Id,
                u.UserName,
                u.DisplayName,
                u.Source,
                u.Kind,
                u.IsServerAdmin,
                u.Disabled,
                u.SecurityStamp,
                u.PasswordChangeAsked != null && u.Source == UserAccount.LocalSource,
                u.SecondStepAsked != null && u.Source == UserAccount.LocalSource
            ))
            .FirstOrDefaultAsync(cancellationToken);
        _sessions[id] = (version, user);
        return user;
    }

    /// <summary>
    /// The account is a server administrator or in a space's built-in Administrators group: the accounts a Local server
    /// lets in (cached until the next change of any account or group, as <see cref="GetSessionUserAsync"/>).
    /// </summary>
    public async Task<bool> IsAdministratorAsync(int id, CancellationToken cancellationToken = default)
    {
        var version = changes.Version;
        if (_administrators.TryGetValue(id, out var cached) && cached.Version == version)
            return cached.Administrator;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var administrator =
            await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.IsServerAdmin, cancellationToken)
            || await db
                .GroupMembers.AsNoTracking()
                .AnyAsync(m => m.UserId == id && m.Group!.BuiltIn == BuiltInGroup.Administrators, cancellationToken);
        _administrators[id] = (version, administrator);
        return administrator;
    }

    /// <summary>Notes when the account last signed in (shown on the accounts page).</summary>
    public async Task RecordSignInAsync(int userId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.LastSignIn, DateTime.UtcNow), cancellationToken);
    }

    /// <summary>Whether an enabled server administrator exists (the setup is done).</summary>
    public async Task<bool> HasServerAdminAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Users.AnyAsync(u => u.IsServerAdmin && !u.Disabled, cancellationToken);
    }

    /// <summary>
    /// The enabled server administrators, at most two: enough to tell whether there is a single one (fast sign-in).
    /// </summary>
    public async Task<IReadOnlyList<int>> GetServerAdminIdsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Users.AsNoTracking()
            .Where(u => u.IsServerAdmin && !u.Disabled)
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .Take(2)
            .ToListAsync(cancellationToken);
    }

    /// <param name="input">The account's values.</param>
    /// <param name="tenantScope">
    /// The library whose groups <see cref="UserInput.GroupIds"/> may name (a library's own administrator); null = any.
    /// </param>
    /// <param name="cancellationToken">Stops the change.</param>
    public async Task<AccessResult<UserInfo>> CreateUserAsync(
        UserInput input,
        int? tenantScope,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var userName = input.UserName?.Trim() ?? string.Empty;
        if (UserNameError(userName) is { } nameError)
            return AccessResult<UserInfo>.Invalid("userName", nameError);
        if (await db.Users.AnyAsync(u => u.UserName == userName, cancellationToken))
            return AccessResult<UserInfo>.Invalid("userName", $"There is already an account named “{userName}”.");
        if (
            await _newPasswords.ErrorAsync(
                db,
                new(input.Password, userName, input.IsServerAdmin, input.GroupIds ?? []),
                cancellationToken
            ) is
            { } passwordError
        )
        {
            return AccessResult<UserInfo>.Invalid("password", passwordError);
        }
        if (KindError(input) is { } kindError)
            return AccessResult<UserInfo>.Invalid("kind", kindError);
        if (DisplayNameError(input.DisplayName) is { } displayError)
            return AccessResult<UserInfo>.Invalid("displayName", displayError);
        if (AccountEmails.Error(input.Email) is { } emailError)
            return AccessResult<UserInfo>.Invalid("email", emailError);

        var user = new UserAccount
        {
            UserName = userName,
            DisplayName = Clean(input.DisplayName),
            PasswordHash = PasswordHashing.Hash(input.Password!),
            Kind = input.Kind,
            IsServerAdmin = input.IsServerAdmin,
            Disabled = input.Disabled,
            SecurityStamp = PasswordHashing.NewStamp(),
            Created = DateTime.UtcNow,
        };
        user.PasswordChangeAsked = AsksPasswordChange(input) ? user.Created : null;
        AccountEmails.Apply(user, input.Email, user.Created);
        db.Users.Add(user);
        if (await ReplaceGroupsAsync(db, user, input.GroupIds ?? [], tenantScope, cancellationToken) is { } groupError)
            return AccessResult<UserInfo>.Invalid("groupIds", groupError);

        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<UserInfo>.Ok((await GetUserAsync(user.Id, cancellationToken))!);
    }

    /// <summary>Deletes the account of that id, unless it is the last server administrator.</summary>
    public async Task<AccessResult<UserInfo>> DeleteUserAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db
            .Users.Include(u => u.Groups)
                .ThenInclude(m => m.Group)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return AccessResult<UserInfo>.Missing();
        if (
            user.IsServerAdmin
            && !user.Disabled
            && !await db.Users.AnyAsync(u => u.Id != id && u.IsServerAdmin && !u.Disabled, cancellationToken)
        )
        {
            return AccessResult<UserInfo>.Conflict("This is the last server administrator: make another one first.");
        }

        var info = ToInfo(user);
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
        changes.Deleted(id);
        return AccessResult<UserInfo>.Ok(info);
    }

    /// <summary>
    /// The name shown of each account of <paramref name="ids"/> that still exists: its display name, else its user
    /// name.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, string>> ShownNamesAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default
    )
    {
        if (ids.Count == 0)
            return new Dictionary<int, string>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var list = ids.Distinct().ToList();
        return await db
            .Users.Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.UserName, cancellationToken);
    }

    /// <summary>Those of <paramref name="ids"/> that are accounts still.</summary>
    public async Task<IReadOnlySet<int>> ExistingUserIdsAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var list = ids.ToList();
        var existing = await db.Users.Where(u => list.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
        return existing.ToHashSet();
    }

    /// <summary>
    /// Ends every session of an account (audit B6): a new security stamp, as a new password gives, so its cookies and
    /// the external player and Flash links it gave stop at their next use. Access tokens stay (they have their own
    /// revoke). False when the account is gone.
    /// </summary>
    public async Task<bool> EndSessionsAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken) is not { } user)
            return false;
        user.SecurityStamp = PasswordHashing.NewStamp();
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return true;
    }

    /// <summary>Whether <paramref name="password"/> is the local account's current one (no sign-in recorded).</summary>
    public async Task<bool> IsPasswordAsync(int id, string? password, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hash = await db
            .Users.Where(u => u.Id == id)
            .Select(u => u.PasswordHash)
            .FirstOrDefaultAsync(cancellationToken);
        return hash is not null && PasswordHashing.Verify(password ?? string.Empty, hash, out _);
    }

    /// <summary>
    /// Gives account <paramref name="id"/> the address <paramref name="email"/> (checked by the caller: confirmed by
    /// the account, plan 2.3), or none when null; the account as it was before, null when it is gone.
    /// </summary>
    public async Task<UserInfo?> SetOwnEmailAsync(int id, string? email, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db
            .Users.Include(u => u.Groups)
                .ThenInclude(m => m.Group)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return null;
        var before = ToInfo(user);
        if (AccountEmails.Apply(user, email ?? string.Empty, DateTime.UtcNow))
        {
            await db.SaveChangesAsync(cancellationToken);
            changes.Changed();
        }
        return before;
    }

    /// <summary>
    /// Asks account <paramref name="id"/> to set up a second step at its next sign-in (an administrator reset it,
    /// plan 4.3), or stops asking (<paramref name="asked"/> false: one was set up). False when the account is gone.
    /// </summary>
    public async Task<bool> SetSecondStepAskedAsync(int id, bool asked, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken) is not { } user)
            return false;
        if ((user.SecondStepAsked is not null) == asked)
            return true;
        user.SecondStepAsked = asked ? DateTime.UtcNow : null;
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return true;
    }

    /// <summary>Changes the password of a local account after checking its current one.</summary>
    public async Task<AccessResult<UserInfo>> ChangeOwnPasswordAsync(
        int id,
        string? current,
        string? password,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return AccessResult<UserInfo>.Missing();
        if (!IsLocal(user))
            return AccessResult<UserInfo>.Invalid("password", "Its sign-in directory keeps this account's password.");
        if (!PasswordHashing.Verify(current ?? string.Empty, user.PasswordHash, out _))
            return AccessResult<UserInfo>.Invalid("current", "This is not the current password.");
        var groups = await db
            .GroupMembers.Where(m => m.UserId == id)
            .Select(m => m.GroupId)
            .ToListAsync(cancellationToken);
        if (
            await _newPasswords.ErrorAsync(
                db,
                new(password, user.UserName, user.IsServerAdmin, groups),
                cancellationToken
            ) is
            { } error
        )
        {
            return AccessResult<UserInfo>.Invalid("password", error);
        }

        user.PasswordHash = PasswordHashing.Hash(password!);
        user.SecurityStamp = PasswordHashing.NewStamp();
        user.PasswordChangeAsked = null;
        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        return AccessResult<UserInfo>.Ok((await GetUserAsync(id, cancellationToken))!);
    }
}
