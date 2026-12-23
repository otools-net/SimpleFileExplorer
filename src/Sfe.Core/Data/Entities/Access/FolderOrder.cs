namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The order an account keeps for one folder of a library, whatever order it lists the other folders in
/// (agents/docs/features/folder-order.md). Kept by path: it follows the folder when SFE renames or moves it.
/// </summary>
public sealed class FolderOrder
{
    /// <inheritdoc/>
    public int Id { get; set; }

    /// <summary>The account that keeps it.</summary>
    public int UserId { get; set; }

    /// <summary>The library the folder is in.</summary>
    public int TenantId { get; set; }

    /// <summary>The folder, relative to the library root, '/' separated; empty for the root itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// The field it is sorted by (a <see cref="Library.SortField"/> name: Name, Modified, Size, Type).
    /// </summary>
    public string Sort { get; set; } = string.Empty;

    /// <summary>Largest, latest or last first.</summary>
    public bool Descending { get; set; }
}
