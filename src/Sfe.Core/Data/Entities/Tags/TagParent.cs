namespace Otools.Net.Sfe.Core.Data;

/// <summary>The child tag "is a" parent tag: tagging a file with the child implies the parent.</summary>
public sealed class TagParent
{
    /// <summary>The tag inherited from.</summary>
    public int ParentId { get; set; }

    /// <summary>The tag inherited from.</summary>
    public Tag? Parent { get; set; }

    /// <summary>The tag inheriting.</summary>
    public int ChildId { get; set; }

    /// <summary>The tag inheriting.</summary>
    public Tag? Child { get; set; }
}
