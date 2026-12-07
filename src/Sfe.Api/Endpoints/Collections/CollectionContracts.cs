namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>A collection as the asker sees it.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Mine">The asker made it, and alone may change it.</param>
/// <param name="Owner">The name shown of the account that made it; null when that account is gone.</param>
/// <param name="Shared">Everyone in the space sees it; false: its owner alone.</param>
/// <param name="Cover">The file shown for it, relative to the library root: the one chosen if the asker sees it, else
/// (for a single collection) the first file the asker sees; null for none.</param>
/// <param name="CoverChosen">The owner chose a cover (it may be hidden from the asker).</param>
/// <param name="CreatedAt">When it was made (UTC).</param>
/// <param name="UpdatedAt">When it or its files last changed (UTC).</param>
public sealed record CollectionView(
    int Id,
    string Name,
    bool Mine,
    string? Owner,
    bool Shared,
    string? Cover,
    bool CoverChosen,
    DateTime CreatedAt,
    DateTime UpdatedAt
)
{
    /// <summary>How many of its files the asker sees; only on the routes of one collection.</summary>
    public int? Count { get; init; }
}

/// <summary>A new collection.</summary>
/// <param name="Name">Its name (1 to 200 characters).</param>
/// <param name="Shared">Everyone in the space sees it; false or left out: its owner alone.</param>
/// <param name="Paths">Files of the library to put into it at once, in this order; left out for none.</param>
public sealed record CollectionCreateInput(string? Name, bool? Shared = null, IReadOnlyList<string>? Paths = null);

/// <summary>A change of a collection's name or sharing; a part left out stays as it is.</summary>
/// <param name="Name">Its new name (1 to 200 characters).</param>
/// <param name="Shared">Everyone in the space sees it; false: its owner alone.</param>
public sealed record CollectionUpdateInput(string? Name = null, bool? Shared = null);

/// <summary>The file shown for a collection.</summary>
/// <param name="Path">One of its files, relative to the library root; null for its first file.</param>
public sealed record CollectionCoverInput(string? Path);

/// <summary>Files to add to a collection, or to move in its order.</summary>
/// <param name="Paths">The files, relative to the library root.</param>
/// <param name="Before">The file of the collection they go before; null or left out: at the end.</param>
public sealed record CollectionItemsInput(IReadOnlyList<string>? Paths, string? Before = null);

/// <summary>Files to take out of a collection (they stay in the library).</summary>
/// <param name="Paths">The files, relative to the library root.</param>
public sealed record CollectionRemoveInput(IReadOnlyList<string>? Paths);
