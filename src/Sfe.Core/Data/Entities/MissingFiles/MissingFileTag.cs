namespace Otools.Net.Sfe.Core.Data;

/// <summary>A tag a missing file had, given back when it is relinked.</summary>
public sealed class MissingFileTag
{
    /// <summary>The missing file.</summary>
    public int MissingFileId { get; set; }

    /// <summary>The missing file.</summary>
    public MissingFile? MissingFile { get; set; }

    /// <summary>The tag.</summary>
    public int TagId { get; set; }

    /// <summary>The tag.</summary>
    public Tag? Tag { get; set; }
}
