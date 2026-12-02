namespace Otools.Net.Sfe.Core.Data;

/// <summary>An indexed folder of the library.</summary>
public sealed class DirectoryEntry : IndexEntry
{
    /// <summary>The folder it is in; null for a folder at the top of a scan.</summary>
    public int? ParentId { get; set; }

    /// <summary>The folder it is in.</summary>
    public DirectoryEntry? Parent { get; set; }

    /// <summary>Its indexed sub-folders.</summary>
    public List<DirectoryEntry> Directories { get; set; } = [];

    /// <summary>Its indexed files.</summary>
    public List<FileEntry> Files { get; set; } = [];
}
