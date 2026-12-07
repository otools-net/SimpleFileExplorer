using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>A collection as its table keeps it.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="OwnerId">The account that made it.</param>
/// <param name="Shared">Everyone in the space sees it.</param>
/// <param name="CoverFileId">The file chosen to show for it; null for none chosen.</param>
/// <param name="CreatedAt">When it was made (UTC).</param>
/// <param name="UpdatedAt">When it or its items last changed (UTC).</param>
public sealed record CollectionInfo(
    int Id,
    string Name,
    int OwnerId,
    bool Shared,
    int? CoverFileId,
    DateTime CreatedAt,
    DateTime UpdatedAt
)
{
    /// <summary>
    /// <paramref name="userId"/> (null: a visitor) may see the collection: its owner, or anyone when it is shared.
    /// </summary>
    public bool IsSeenBy(int? userId) => Shared || OwnerId == userId;
}

/// <summary>How a change to a collection went.</summary>
public enum CollectionChange
{
    /// <summary>Done.</summary>
    Done,

    /// <summary>The collection isn't there (or was deleted meanwhile).</summary>
    NotFound,

    /// <summary>
    /// Refused: the collection would hold more than <see cref="CollectionLimits.MaxItems"/> files, or the account
    /// more than <see cref="CollectionLimits.MaxPerAccount"/> collections.
    /// </summary>
    Full,

    /// <summary>Refused: the cover named isn't one of the collection's files.</summary>
    NotAnItem,
}

/// <summary>What an addition of files did.</summary>
/// <param name="Status">Done, or why nothing changed.</param>
/// <param name="Added">The files added (those already in it stay where they are).</param>
public sealed record CollectionAddition(CollectionChange Status, int Added = 0);

/// <summary>A page of a collection's items.</summary>
/// <param name="Items">The files, in the collection's order.</param>
/// <param name="Next">The cursor of the next page; null on the last one.</param>
public sealed record CollectionItemPage(IReadOnlyList<LibraryItem> Items, string? Next);

/// <summary>A file of a collection, for a public link to it.</summary>
/// <param name="FileId">The file's id in the index: its name in the link's paths.</param>
/// <param name="FullPath">The file's full path on the disk.</param>
public sealed record CollectionFile(int FileId, string FullPath);

/// <summary>A page of a collection's files.</summary>
/// <param name="Files">The files, in the collection's order.</param>
/// <param name="Next">The cursor of the next page; null on the last one.</param>
public sealed record CollectionFilePage(IReadOnlyList<CollectionFile> Files, string? Next);
