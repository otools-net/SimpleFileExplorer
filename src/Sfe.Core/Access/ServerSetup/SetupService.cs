using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.ServerSetup;

/// <summary>
/// The first administrator. Until one exists, nothing but the setup page works; the page needs the code set in the
/// environment (<see cref="SetupOptions.Code"/>), so only whoever runs the server can claim it.
/// </summary>
public sealed class SetupService(
    IDbContextFactory<AccessDbContext> dbFactory,
    AccessService accounts,
    AccessChanges changes,
    IOptionsMonitor<SetupOptions> options,
    GeneratedSetupCode generatedCode,
    ILogger<SetupService> logger
)
{
    private (long Version, bool HasAdmin)? _hasAdmin;
    private (long Version, bool HasAccounts)? _hasAccounts;

    /// <summary>
    /// No server administrator yet. Asked on every request: cached until the next change of the accounts.
    /// </summary>
    public async Task<bool> IsRequiredAsync(CancellationToken cancellationToken = default)
    {
        var version = changes.Version;
        if (_hasAdmin is { } cached && cached.Version == version)
            return !cached.HasAdmin;

        var hasAdmin = await accounts.HasServerAdminAsync(cancellationToken);
        _hasAdmin = (version, hasAdmin);
        return !hasAdmin;
    }

    /// <summary>
    /// A new install: no account at all yet (not even a disabled one), and not in recovery. Its setup may skip the code
    /// for a visitor on this computer (<see cref="SetupOptions.LocalWithoutCode"/>, decided by the Api); an install
    /// whose administrators were all disabled or deleted still needs it.
    /// </summary>
    public async Task<bool> IsFreshAsync(CancellationToken cancellationToken = default)
    {
        if (options.CurrentValue.Recover || !await IsRequiredAsync(cancellationToken))
            return false;
        var version = changes.Version;
        if (_hasAccounts is { } cached && cached.Version == version)
            return !cached.HasAccounts;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hasAccounts = await db.Users.AnyAsync(cancellationToken);
        _hasAccounts = (version, hasAccounts);
        return !hasAccounts;
    }

    /// <summary>Where the first setup stands: whether it is needed and how it may be done.</summary>
    public async Task<SetupState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var setup = options.CurrentValue;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var library = await db
            .Tenants.AsNoTracking()
            .Where(t => t.IsDefault)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var required = await IsRequiredAsync(cancellationToken);
        if (required || setup.Recover)
            setup = EnsureCode(setup);
        var code = setup.Code?.Trim();
        return new SetupState(
            required,
            required || setup.Recover,
            setup.HasUsableCode,
            !string.IsNullOrEmpty(code) && code.Length < SetupOptions.MinimumCodeLength,
            setup.Recover,
            SetupOptions.MinimumCodeLength,
            library ?? "Library",
            setup.CodeIsGenerated,
            setup.CodeFile
        );
    }

    /// <summary>
    /// Creates the first server administrator (or, in recovery, resets the password of a local one with that name,
    /// enables it and makes it an administrator) and puts it in the first library's Administrators group.
    /// </summary>
    /// <param name="input">What the setup page sent.</param>
    /// <param name="codeWaived">
    /// The visitor may skip the code: a new install (<see cref="IsFreshAsync"/>, checked again here) set up from the
    /// server's own computer, as the Api decided.
    /// </param>
    /// <param name="cancellationToken">Stops the setup.</param>
    public async Task<AccessResult<SessionUser>> CompleteAsync(
        SetupInput input,
        bool codeWaived = false,
        CancellationToken cancellationToken = default
    )
    {
        var setup = options.CurrentValue;
        if (!setup.Recover && !await IsRequiredAsync(cancellationToken))
            return AccessResult<SessionUser>.Conflict("The server is set up already: sign in instead.");
        codeWaived = codeWaived && await IsFreshAsync(cancellationToken);
        if (CodeRefusal(setup, input, codeWaived) is { } refused)
            return refused;

        var libraryName = input.LibraryName?.Trim();
        if (libraryName is { Length: > AccessService.MaxNameLength })
        {
            return AccessResult<SessionUser>.Invalid(
                "libraryName",
                $"A space's name can have at most {AccessService.MaxNameLength} characters."
            );
        }

        var tenant = await accounts.EnsureDefaultTenantAsync("Library", cancellationToken);
        var result = await SaveAdministratorAsync(input, setup.Recover, cancellationToken);
        if (result.Status != AccessStatus.Ok)
            return result.As<SessionUser>();

        await AddToAdministratorsAsync(tenant.Id, result.Value!.Id, cancellationToken);
        if (!string.IsNullOrEmpty(libraryName) && libraryName != tenant.Name && !setup.Recover)
        {
            await accounts.UpdateTenantAsync(
                tenant.Id,
                new TenantInput(libraryName, GuestAccess: tenant.GuestAccess, Disabled: tenant.Disabled),
                cancellationToken
            );
        }

        LogDone(setup.Recover, codeWaived, result.Value!.UserName);
        return AccessResult<SessionUser>.Ok((await accounts.GetSessionUserAsync(result.Value.Id, cancellationToken))!);
    }

    /// <summary>Why the setup code doesn't let the visitor in (none set, or not this one); null when it does.</summary>
    private AccessResult<SessionUser>? CodeRefusal(SetupOptions setup, SetupInput input, bool codeWaived)
    {
        if (codeWaived)
            return null;
        if (!setup.HasUsableCode)
        {
            return AccessResult<SessionUser>.Conflict(
                "The server has no setup code: set one in its environment first."
            );
        }

        if (setup.Matches(input.Code))
            return null;
        logger.LogSecurityWarning("Setup refused: wrong setup code");
        return AccessResult<SessionUser>.Invalid("code", "This is not the server's setup code.");
    }

    /// <summary>
    /// The first server administrator created; in recovery, the local account of that name (when there is one)
    /// enabled, unlocked and made an administrator, with the new password.
    /// </summary>
    private async Task<AccessResult<UserInfo>> SaveAdministratorAsync(
        SetupInput input,
        bool recover,
        CancellationToken cancellationToken
    )
    {
        var userName = input.UserName?.Trim() ?? string.Empty;
        var existing = recover ? await FindLocalAsync(userName, cancellationToken) : null;
        if (existing is null)
        {
            return await accounts.CreateUserAsync(
                new UserInput(userName, input.DisplayName, input.Password, IsServerAdmin: true),
                null,
                cancellationToken
            );
        }

        return await accounts.UpdateUserAsync(
            existing.Id,
            new UserInput(
                existing.UserName,
                input.DisplayName ?? existing.DisplayName,
                input.Password,
                existing.Kind == UserKind.Guest ? UserKind.User : existing.Kind,
                IsServerAdmin: true,
                Disabled: false,
                Unlock: true
            ),
            null,
            cancellationToken
        );
    }

    private async Task AddToAdministratorsAsync(int tenantId, int userId, CancellationToken cancellationToken)
    {
        if (
            await accounts.GetBuiltInGroupAsync(tenantId, BuiltInGroup.Administrators, cancellationToken) is
            { } administrators
        )
        {
            await accounts.AddToGroupAsync(userId, administrators.Id, cancellationToken);
        }
    }

    private void LogDone(bool recover, bool codeWaived, string userName)
    {
        logger.LogSecurityWarning(
            recover ? "Recovery: {User} is a server administrator again. Turn Sfe:Setup:Recover off."
                : codeWaived
                    ? "Setup done from the server's own computer, without the setup code: "
                        + "{User} is the server administrator."
                : "Setup done: {User} is the server administrator. Sfe:Setup:Code is no longer needed.",
            userName
        );
    }

    /// <summary>
    /// Without a code in the configuration, the one the server makes itself (Program.cs also does it at start-up and
    /// prints it): the setup page needs one.
    /// </summary>
    private SetupOptions EnsureCode(SetupOptions setup)
    {
        if (!string.IsNullOrWhiteSpace(setup.Code))
            return setup;
        try
        {
            generatedCode.Ensure();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(
                ex,
                "Cannot write the setup code to {Path}: set Sfe:Setup:Code instead",
                generatedCode.FilePath
            );
        }

        return options.CurrentValue;
    }

    private async Task<UserAccount?> FindLocalAsync(string userName, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserName == userName && u.Source == UserAccount.LocalSource, cancellationToken);
    }
}
