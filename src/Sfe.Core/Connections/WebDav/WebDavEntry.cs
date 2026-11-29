using Otools.Net.Sfe.Core.Connections.Nextcloud;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>One item of a <c>PROPFIND</c>'s answer, with the properties the server gave (status 200).</summary>
/// <param name="Path">Decoded, from the connection's address (not its root folder), without <c>/</c> at either
/// end.</param>
/// <param name="Id">Nextcloud's <c>oc:fileid</c>: kept across moves and renames.</param>
/// <param name="Permissions">Nextcloud's <c>oc:permissions</c> letters (<see cref="NextcloudPermissions"/>).</param>
/// <param name="HasPreview">Nextcloud's <c>nc:has-preview</c>; null when not told.</param>
internal sealed record WebDavEntry(
    string Path,
    bool IsFolder,
    long? Length,
    DateTime? Modified,
    long? QuotaUsed = null,
    long? QuotaAvailable = null,
    string? Id = null,
    string? Permissions = null,
    bool? HasPreview = null
);
