using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>A password about to be set, with what decides its rules.</summary>
/// <param name="UserName">The account's name, which the password may not be.</param>
/// <param name="ServerAdmin">The account is (or will be) a server administrator.</param>
/// <param name="GroupIds">Its groups (as they will be): one of a space's Administrators makes it an
/// administrator.</param>
internal sealed record PasswordCandidate(
    string? Password,
    string UserName,
    bool ServerAdmin,
    IReadOnlyCollection<int> GroupIds
);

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
