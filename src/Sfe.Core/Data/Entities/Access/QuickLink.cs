namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A folder or file of a library that a user keeps at hand in the sidebar (Quick links), or a search saved there
/// (<see cref="Query"/> set: a search link, whose <see cref="Path"/> is the folder searched). Kept by path, as the
/// user saw it: a link whose target went away stays, shown as missing, until the user removes it.
/// </summary>
public sealed class QuickLink
{
    /// <summary>The longest name of a search link, in characters.</summary>
    public const int MaxNameLength = 100;

    /// <summary>The link's id.</summary>
    public int Id { get; set; }

    /// <summary>The account whose link it is.</summary>
    public int UserId { get; set; }

    /// <summary>The library the target is in.</summary>
    public int TenantId { get; set; }

    /// <summary>Relative to the library root, '/' separated; empty for the root itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>A folder (else a file), as it was when added; true for a search link.</summary>
    public bool IsFolder { get; set; }

    /// <summary>Order in the user's list, from 0.</summary>
    public int Position { get; set; }

    /// <summary>The search a search link runs, as typed; null for a link to a folder or file.</summary>
    public string? Query { get; set; }

    /// <summary>The name the user gave a search link; null for a link to a folder or file.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// The order a search link lists its matches in (a <see cref="Library.SortField"/> name); null for the
    /// search's default order, and for a link to a folder or file.
    /// </summary>
    public string? Sort { get; set; }

    /// <summary>A search link's order is largest, latest or last first; null when not.</summary>
    public bool? Descending { get; set; }
}
