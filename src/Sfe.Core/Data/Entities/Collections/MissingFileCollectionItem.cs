namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A collection that held a missing file, and where: the file goes back there when it is relinked
/// (<see cref="CollectionItem"/>).
/// </summary>
public sealed class MissingFileCollectionItem
{
    /// <summary>The missing file.</summary>
    public int MissingFileId { get; set; }

    /// <summary>The missing file.</summary>
    public MissingFile? MissingFile { get; set; }

    /// <summary>The collection.</summary>
    public int CollectionId { get; set; }

    /// <summary>The collection.</summary>
    public Collection? Collection { get; set; }

    /// <summary>Its place in the collection (<see cref="CollectionItem.Position"/>).</summary>
    public long Position { get; set; }
}
