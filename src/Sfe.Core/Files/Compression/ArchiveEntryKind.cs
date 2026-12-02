namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>What an entry of an archive is.</summary>
public enum ArchiveEntryKind
{
    /// <summary>A file, with its data.</summary>
    File = 0,

    /// <summary>A folder.</summary>
    Folder = 1,

    /// <summary>A symbolic or hard link: listed, never created on extraction.</summary>
    Link = 2,

    /// <summary>A device, a FIFO, a socket: listed, never created.</summary>
    Other = 3,
}
