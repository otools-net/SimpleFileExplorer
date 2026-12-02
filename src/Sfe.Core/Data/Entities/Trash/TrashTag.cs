namespace Otools.Net.Sfe.Core.Data;

/// <summary>A tag of a file in the trash, given back by a restore.</summary>
public sealed class TrashTag
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>The trash entry.</summary>
    public int TrashEntryId { get; set; }

    /// <summary>The trash entry.</summary>
    public TrashEntry? Entry { get; set; }

    /// <summary>The file, relative to the trashed item ('/' separated); empty for the trashed file itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The tag.</summary>
    public int TagId { get; set; }

    /// <summary>The tag.</summary>
    public Tag? Tag { get; set; }
}
