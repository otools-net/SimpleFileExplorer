namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// One file or folder of a public share of <see cref="PublicShareKind.Items"/> (a selection, or a search's results
/// frozen when the share was made), in the order the owner gave them.
/// </summary>
public sealed class PublicShareItem
{
    /// <summary>The share it belongs to.</summary>
    public long ShareId { get; set; }

    /// <summary>Its place in the share's list, from 0.</summary>
    public int Position { get; set; }

    /// <summary>Relative to the library root, '/' separated.</summary>
    public string Path { get; set; } = string.Empty;
}
