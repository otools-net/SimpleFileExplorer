using Otools.Net.Sfe.Core.Files.Compression;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// An archive a job may extract: its full path (<paramref name="Source"/>), its library path, its file name and its
/// format.
/// </summary>
internal sealed record ArchiveToExtract(string Source, string SourcePath, string Name, ArchiveFormat Format);
