namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>Who <see cref="ArchiveReader.ReadThrough"/> tells of each entry it passes, and what it refuses.</summary>
/// <param name="Visit">
/// Given each entry with its data (files only), which it reads (or not) before returning: the stream ends with the
/// visit.
/// </param>
public sealed record ArchivePass(Action<ArchiveEntry, Func<Stream>> Visit)
{
    /// <summary>Told how far into the archive's file the pass is, after each file.</summary>
    public Action<long>? Read { get; init; }

    /// <summary>
    /// A 7z whose list is larger than this many bytes is refused before it is read (<see cref="SevenZipList"/>).
    /// </summary>
    public long MaxSevenZipList { get; init; } = SevenZipList.DefaultMaxMegabytes * 1024L * 1024;
}
