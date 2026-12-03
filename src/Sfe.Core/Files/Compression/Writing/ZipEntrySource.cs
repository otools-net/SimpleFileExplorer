namespace Otools.Net.Sfe.Core.Files.Compression.Writing;

/// <summary>A file entry <see cref="ZipWriter.AddFileAsync"/> writes, and where its data comes from.</summary>
/// <param name="Name">Its path in the zip (segments joined by <c>/</c>).</param>
/// <param name="Modified">Its modified time (local).</param>
/// <param name="Input">Its data, read to its end (it need not seek).</param>
public sealed record ZipEntrySource(string Name, DateTime Modified, Stream Input);
