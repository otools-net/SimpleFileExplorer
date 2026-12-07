namespace Otools.Net.Sfe.Core.Data;

/// <summary>A file of a <see cref="Collection"/>, at its place in the collection's order.</summary>
public sealed class CollectionItem
{
    /// <summary>The collection.</summary>
    public int CollectionId { get; set; }

    /// <summary>The collection.</summary>
    public Collection? Collection { get; set; }

    /// <summary>The file: the index's row, which renames and moves keep.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>
    /// Its place: items are listed by it, smallest first. Spaced out (<see cref="Collections.CollectionPositions"/>),
    /// so that a block of items moves between two others without renumbering the rest.
    /// </summary>
    public long Position { get; set; }
}
