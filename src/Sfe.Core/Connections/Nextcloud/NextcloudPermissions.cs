using Otools.Net.Sfe.Core.Connections.WebDav;

namespace Otools.Net.Sfe.Core.Connections.Nextcloud;

/// <summary>
/// What Nextcloud's <c>oc:permissions</c> letters say SFE may do with an item: <c>W</c> a file's content may be
/// written, <c>C</c> / <c>K</c> files / folders may be made in a folder (others: <c>G</c> read, <c>D</c> delete,
/// <c>N</c> rename, <c>V</c> move, <c>R</c> share, <c>S</c> shared, <c>M</c> mounted).
/// </summary>
internal static class NextcloudPermissions
{
    /// <summary>
    /// A folder nothing may be made in, a file that may not be written (shared for viewing only); false when the
    /// server tells no letters (a plain WebDAV server).
    /// </summary>
    public static bool IsReadOnly(WebDavEntry entry) =>
        entry.Permissions is { } letters
        && (entry.IsFolder ? !letters.Contains('C') && !letters.Contains('K') : !letters.Contains('W'));
}
