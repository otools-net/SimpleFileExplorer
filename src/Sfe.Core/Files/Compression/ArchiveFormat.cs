namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>The archives SFE reads (agents/docs/features/archive-reading.md, "Formats").</summary>
public enum ArchiveFormat
{
    /// <summary>A zip (<c>.zip</c>).</summary>
    Zip,

    /// <summary>A 7-Zip archive (<c>.7z</c>).</summary>
    SevenZip,

    /// <summary>A RAR archive (<c>.rar</c>).</summary>
    Rar,

    /// <summary>A tar, not compressed (<c>.tar</c>).</summary>
    Tar,

    /// <summary>A tar compressed with gzip (<c>.tar.gz</c>, <c>.tgz</c>).</summary>
    TarGzip,

    /// <summary>A tar compressed with bzip2 (<c>.tar.bz2</c>, <c>.tbz2</c>).</summary>
    TarBzip2,

    /// <summary>A tar compressed with xz (<c>.tar.xz</c>, <c>.txz</c>).</summary>
    TarXz,

    /// <summary>One file compressed alone (<c>.gz</c>, <c>.bz2</c>, <c>.xz</c>): extracted, never explored.</summary>
    Single,
}
