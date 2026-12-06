using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.SigningIn;

/// <summary>
/// The groups of an account that come from outside SFE: those whose <see cref="UserGroup.ExternalName"/> names a
/// group of a directory or sign-in provider follow that group's members at each sign-in; groups without one (members
/// added by hand) are left alone.
/// </summary>
internal static class DirectoryGroups
{
    /// <summary>
    /// Brings <paramref name="user"/>'s mapped groups in line with <paramref name="external"/> (compared ignoring case);
    /// the account must be loaded with its memberships and their groups. Nothing is saved.
    /// </summary>
    public static async Task SyncAsync(
        AccessDbContext db,
        UserAccount user,
        IReadOnlyCollection<string> external,
        CancellationToken cancellationToken
    )
    {
        var mapped = await db.Groups.Where(g => g.ExternalName != null).ToListAsync(cancellationToken);
        var wanted = mapped
            .Where(g => external.Contains(g.ExternalName!, StringComparer.OrdinalIgnoreCase))
            .Select(g => g.Id)
            .ToHashSet();
        user.Groups.RemoveAll(m => m.Group?.ExternalName is not null && !wanted.Contains(m.GroupId));
        foreach (var groupId in wanted.Where(id => user.Groups.All(m => m.GroupId != id)))
            user.Groups.Add(new GroupMember { GroupId = groupId });
    }
}
