using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The right of the network drive (agents/docs/features/webdav-server.md), a part of <see cref="RightCatalog.All"/>
/// kept in its own file: never a guest's, given once to the Administrators group of existing spaces
/// (<see cref="Since"/>; the owner's choice, 2026-12-06). It does nothing while the space's WebDAV is off
/// (<c>WebDav:Enabled</c>, off by default).
/// </summary>
internal static class WebDavRights
{
    /// <summary>The catalog revision this right came with.</summary>
    private const int Since = 22;

    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        // Read: a mounted drive reads with files.view and files.download besides; writes need their own rights.
        new(
            Rights.WebDav,
            RightScope.Tenant,
            false,
            [BuiltInGroup.Administrators],
            "Library",
            "Use the space as a network drive",
            "Open the space's files from Windows Explorer, macOS Finder or an app with WebDAV, signing in with an "
                + "access token. This works only after an administrator turns on WebDAV for the space.",
            Since,
            RightKind.Read
        ),
    ];
}
