namespace Otools.Net.Sfe.Core.Data;

/// <summary>A tag set on an indexed file.</summary>
public sealed class FileTag
{
    /// <summary>The file.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>The tag.</summary>
    public int TagId { get; set; }

    /// <summary>The tag.</summary>
    public Tag? Tag { get; set; }
}
