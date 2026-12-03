namespace Otools.Net.Sfe.Core.Files.PropertyReads;

/// <summary>What a property job works out.</summary>
public enum PropertyJobKind
{
    /// <summary>Counts a folder's files, folders and bytes on the disk.</summary>
    Count,

    /// <summary>Reads a file whole for its checksum.</summary>
    Checksum,
}
