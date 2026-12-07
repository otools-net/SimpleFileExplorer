namespace Otools.Net.Sfe.Core.Data;

/// <summary>The description of a missing file (<see cref="FileNote"/>), given back when it is relinked.</summary>
public sealed class MissingFileNote
{
    /// <summary>The missing file.</summary>
    public int MissingFileId { get; set; }

    /// <summary>The missing file.</summary>
    public MissingFile? MissingFile { get; set; }

    /// <summary>The description, in Markdown.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>The account that wrote it last; null when unknown.</summary>
    public int? AuthorId { get; set; }

    /// <summary>When it was written last (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
