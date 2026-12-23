namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A place a guest may reach in a public share.</summary>
/// <param name="Relative">Its path from the space's root, as the file system names it.</param>
/// <param name="FullPath">Its full path on the disk.</param>
/// <param name="IsFolder">A folder (else a file).</param>
/// <param name="Shown">Its path as the guest names it: from the share's folder, or from an item's position.</param>
/// <param name="IsTarget">The share's own file or folder, or one of its items, itself.</param>
internal sealed record SharedPlace(string Relative, string FullPath, bool IsFolder, string Shown, bool IsTarget);
