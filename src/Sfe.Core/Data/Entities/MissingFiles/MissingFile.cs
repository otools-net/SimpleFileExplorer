namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A file with tags, a rating or favourites that a scan no longer found, kept with them until it turns up again
/// (moved, renamed, its drive back) and is relinked, see <see cref="FileTracking.RelinkService"/>. Its own table
/// rather than a flag on <c>Files</c>: searches and folder deletes stay as they are.
/// </summary>
public sealed class MissingFile
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>Absolute physical path where the file was.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>File name without extension, as in <see cref="IndexEntry.Name"/>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The extension with its dot, as in <see cref="FileEntry.Extension"/>.</summary>
    public string Extension { get; set; } = string.Empty;

    /// <summary>The size in bytes when it was last indexed.</summary>
    public long Size { get; set; }

    /// <summary>Its fingerprint (<see cref="Indexing.FileFingerprint"/>); null when none was computed.</summary>
    public string? Sha1 { get; set; }

    /// <summary>Its last change when it was last indexed.</summary>
    public DateTime LastWriteTime { get; set; }

    /// <summary>When the file was first indexed: the file it moved to was indexed later.</summary>
    public DateTime RegisterTime { get; set; }

    /// <summary>When the scan noticed it was gone.</summary>
    public DateTime MissingSince { get; set; }

    /// <summary>Its rating (<see cref="FileEntry.Rating"/>); null when it had none.</summary>
    public int? Rating { get; set; }

    /// <summary>The tags it had.</summary>
    public List<MissingFileTag> TagLinks { get; set; } = [];

    /// <summary>The accounts that had it among their favourites.</summary>
    public List<MissingFileFavourite> Favourites { get; set; } = [];

    /// <summary>The collections it was in, and where.</summary>
    public List<MissingFileCollectionItem> CollectionItems { get; set; } = [];

    /// <summary>Its description; null when it had none.</summary>
    public MissingFileNote? Note { get; set; }

    /// <inheritdoc/>
    public override string ToString() => FullName;
}
