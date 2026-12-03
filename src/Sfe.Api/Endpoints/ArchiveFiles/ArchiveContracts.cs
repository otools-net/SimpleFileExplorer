using Otools.Net.Sfe.Api.Security.PlayerLinks;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>Files and folders to download as one zip.</summary>
/// <param name="Paths">The files and folders (root-relative).</param>
public sealed record ArchiveRequest(IReadOnlyList<string?>? Paths);

/// <summary>Where to download a zip made for the caller.</summary>
/// <param name="Url">Where the browser downloads the zip, once, within <see cref="ArchiveLinks.Lifetime"/>.</param>
/// <param name="FileName">The name it downloads as.</param>
public sealed record ArchiveLink(string Url, string FileName);
