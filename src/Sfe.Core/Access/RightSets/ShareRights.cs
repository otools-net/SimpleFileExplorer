using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The rights of public shares (agents/docs/features/public-shares.md), a part of <see cref="RightCatalog.All"/> kept
/// in its own file: never a guest's, given to the built-in groups of existing spaces once (<see cref="Since"/>). Both
/// do nothing while the space's shares are off (<c>Shares:Enabled</c>, off by default).
/// </summary>
internal static class ShareRights
{
    /// <summary>The catalog revision these rights came with.</summary>
    private const int Since = 21;

    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        // Write: it publishes rows that other people use (agents/docs/features/right-kinds.md); a folder only has to
        // be readable, since nothing on the disk changes.
        new(
            Rights.Share,
            RightScope.Tenant,
            false,
            [BuiltInGroup.Administrators, BuiltInGroup.Users],
            "Sharing",
            "Share with people without an account",
            "Give links to files and folders that people who have no account can open. This works only after an "
                + "administrator turns on public shares for the space.",
            Since,
            RightKind.Write,
            FolderPolicies.FolderLevel.Read
        ),
        new(
            Rights.ManageShares,
            RightScope.Tenant,
            false,
            [BuiltInGroup.Administrators],
            "Sharing",
            "Manage public shares",
            "Turn public shares on or off for the space, set their limits, and see and end the links that its "
                + "accounts gave.",
            Since,
            RightKind.Write
        ),
    ];
}
