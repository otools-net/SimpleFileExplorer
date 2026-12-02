namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A tag, modelled on TagStudio's: names need not be unique, a tag can go by a shorthand and aliases, and it
/// inherits from parent tags, so a file tagged "Shrek" is also found by searching for its parent "Character".
/// </summary>
public sealed class Tag
{
    /// <summary>The tag's id.</summary>
    public int Id { get; set; }

    /// <summary>Its name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Short name, searchable like the name; used to disambiguate child tags.</summary>
    public string? Shorthand { get; set; }

    /// <summary>Slug of a <see cref="Tagging.TagColors"/> entry; null for the uncolored default.</summary>
    public string? Color { get; set; }

    /// <summary>Tags inheriting from a category tag are grouped under it when a file's tags are listed.</summary>
    public bool IsCategory { get; set; }

    /// <summary>Files with this tag are left out of search results unless the search asks for the tag.</summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Parent whose shorthand (or name) is shown in parentheses after the name to tell same-named tags apart:
    /// "Freddy (FNAF)". Always one of the parents.
    /// </summary>
    public int? DisambiguationId { get; set; }

    /// <summary>The parent named after the name (<see cref="DisambiguationId"/>).</summary>
    public Tag? Disambiguation { get; set; }

    /// <summary>Its other names.</summary>
    public List<TagAlias> Aliases { get; set; } = [];

    /// <summary>The tags it inherits from.</summary>
    public List<TagParent> ParentLinks { get; set; } = [];

    /// <summary>The tags inheriting from it.</summary>
    public List<TagParent> ChildLinks { get; set; } = [];

    /// <summary>The files that have it.</summary>
    public List<FileTag> FileLinks { get; set; } = [];

    /// <summary>When it was last searched or viewed; null before.</summary>
    public TagActivity? Activity { get; set; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}
