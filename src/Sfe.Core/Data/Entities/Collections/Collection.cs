namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A collection (an album, agents/docs/features/collections.md): files of the space picked by one account and kept in
/// an order of its own, wherever they are in the library. Kept in each space's index: its items name the index's
/// file rows, so they follow those through renames and moves.
/// </summary>
public sealed class Collection
{
    /// <summary>The most characters a <see cref="Name"/> may have.</summary>
    public const int MaxNameLength = 200;

    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>The name its owner gave it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The account that made it and alone changes it (an id of the accounts' database: no foreign key).
    /// </summary>
    public int OwnerId { get; set; }

    /// <summary>Everyone in the space sees it (each only the files they may see); false: its owner alone.</summary>
    public bool Shared { get; set; }

    /// <summary>
    /// The file shown for it, one of its items; null for the first one. No foreign key: SQL Server refuses a second
    /// path from <c>Files</c> to <see cref="CollectionItem"/>; a cover no longer among the items is ignored.
    /// </summary>
    public int? CoverFileId { get; set; }

    /// <summary>When it was made (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When it or its items last changed (UTC).</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Its files.</summary>
    public List<CollectionItem> Items { get; set; } = [];
}
