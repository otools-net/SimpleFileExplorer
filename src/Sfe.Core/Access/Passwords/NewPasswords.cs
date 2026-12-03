using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>
/// The check of every new password of a local account (<see cref="PasswordRules"/>, audit B3), with an
/// administrator's longer minimum: <see cref="AccessService"/>'s create, update and own change go through it.
/// </summary>
internal sealed class NewPasswords(IOptionsMonitor<SecurityOptions> security)
{
    /// <summary>Why <paramref name="candidate"/> can't be set, or null when it can.</summary>
    public async Task<string?> ErrorAsync(
        AccessDbContext db,
        PasswordCandidate candidate,
        CancellationToken cancellationToken
    )
    {
        var groupIds = candidate.GroupIds;
        var administrator =
            candidate.ServerAdmin
            || await db
                .Groups.AsNoTracking()
                .AnyAsync(g => groupIds.Contains(g.Id) && g.BuiltIn == BuiltInGroup.Administrators, cancellationToken);
        return PasswordRules.Error(candidate.Password, candidate.UserName, MinimumLength(administrator));
    }

    /// <summary>The shortest password of an account (<see cref="PasswordRules.MinimumFor"/>).</summary>
    public int MinimumLength(bool administrator)
    {
        var options = security.CurrentValue;
        return PasswordRules.MinimumFor(
            administrator,
            options.MinimumPasswordLength,
            options.AdministratorMinimumPasswordLength
        );
    }
}
