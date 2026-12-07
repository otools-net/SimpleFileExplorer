namespace Otools.Net.Sfe.Core.Data;

/// <summary>The description of a file of the trash (<see cref="FileNote"/>), given back by a restore.</summary>
public sealed class TrashNote
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>The trash entry.</summary>
    public int TrashEntryId { get; set; }

    /// <summary>The trash entry.</summary>
    public TrashEntry? Entry { get; set; }

    /// <summary>The file, relative to the trashed item ('/' separated); empty for the trashed file itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The description, in Markdown.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>The account that wrote it last; null when unknown.</summary>
    public int? AuthorId { get; set; }

    /// <summary>When it was written last (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
