using Otools.Net.Sfe.Core.Access.FolderPolicies;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>A file or folder of a space that a WebDAV request may see (<see cref="DavPlaces"/>).</summary>
/// <param name="Relative">Its path from the space's top, as the file system names it.</param>
/// <param name="Info">It on the disk.</param>
/// <param name="Access">What the request may do there (folder rules applied, where it really is too).</param>
public sealed record DavPlace(string Relative, FileSystemInfo Info, FolderAccess Access)
{
    /// <summary>A folder (else a file).</summary>
    public bool IsFolder => Info is DirectoryInfo;
}
