namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>How much one page of <see cref="ArchiveCatalog.FindIn"/> holds and may cost.</summary>
/// <param name="Limit">Items at most on the page.</param>
/// <param name="Budget">
/// Time looked through at most: a page cut short by it has fewer than <paramref name="Limit"/> and a <c>Next</c> to go
/// on.
/// </param>
/// <param name="Chunk">Names looked through by one query (tests make it small).</param>
public sealed record PageBounds(int Limit, TimeSpan Budget, int Chunk = ArchiveCatalog.SearchChunk);
