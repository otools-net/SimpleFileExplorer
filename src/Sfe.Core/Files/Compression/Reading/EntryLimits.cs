namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>What <see cref="ArchiveReader.OpenEntry"/> refuses to do to reach one entry's data.</summary>
/// <param name="MaxSkipped">
/// Bytes of the entries before it a solid 7z or rar, or a compressed tar, may unpack to reach it (as declared, which is
/// what the decoder produces); past it the entry is refused (<see cref="ArchiveException.TooFar"/>) before any is
/// unpacked.
/// </param>
/// <param name="MaxSevenZipList">A 7z whose list is larger than this many bytes is refused before it is read
/// (<see cref="SevenZipList"/>).</param>
public sealed record EntryLimits(
    long MaxSkipped = long.MaxValue,
    long MaxSevenZipList = SevenZipList.DefaultMaxMegabytes * 1024L * 1024
);
