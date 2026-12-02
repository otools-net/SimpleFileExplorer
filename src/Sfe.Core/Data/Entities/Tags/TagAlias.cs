namespace Otools.Net.Sfe.Core.Data;

/// <summary>Alternate name of a tag.</summary>
public sealed class TagAlias
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>The tag.</summary>
    public int TagId { get; set; }

    /// <summary>The tag.</summary>
    public Tag? Tag { get; set; }

    /// <summary>The other name, searchable like the tag's own.</summary>
    public string Name { get; set; } = string.Empty;
}
