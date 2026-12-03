using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// What the parts of <see cref="RightCatalog.All"/> build their definitions with: the default groups, the kinds and
/// the folder levels in short. Apart from <see cref="RightCatalog"/>, which reads those parts while it initializes.
/// </summary>
internal static class RightBuilders
{
    internal static readonly BuiltInGroup[] Everyone =
    [
        BuiltInGroup.Administrators,
        BuiltInGroup.Users,
        BuiltInGroup.Guests,
    ];
    internal static readonly BuiltInGroup[] Members = [BuiltInGroup.Administrators, BuiltInGroup.Users];
    internal static readonly BuiltInGroup[] Administrators = [BuiltInGroup.Administrators];

    // Kind and AtFolder (agents/docs/features/folder-access.md): a right is Write when any of its routes changes
    // something; it needs Write at a folder only when it changes the library's files on disk. Index-only changes
    // (tags, relinks, removal from the index) need the folder to be readable.
    internal const RightKind R = RightKind.Read;
    internal const RightKind W = RightKind.Write;
    internal const FolderLevel Readable = FolderLevel.Read;
    internal const FolderLevel Writable = FolderLevel.Write;

    internal static RightDefinition Tenant(string id, RightGrant grant, RightTexts texts, int since = 0)
    {
        var (area, title, description) = texts;
        return new(
            id,
            RightScope.Tenant,
            grant.GuestAllowed,
            grant.Defaults,
            area,
            title,
            description,
            since,
            grant.Kind,
            grant.AtFolder
        );
    }

    internal static RightDefinition Server(string id, RightKind kind, string title, string description) =>
        new(id, RightScope.Server, false, [], "Server", title, description, Kind: kind);
}
