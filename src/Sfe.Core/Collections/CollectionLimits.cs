namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// The caps of collections (agents/docs/features/collections.md): they keep every change to a collection, and every
/// list of them, small whatever the size of the library.
/// </summary>
public static class CollectionLimits
{
    /// <summary>
    /// The most files a collection holds: an album, not a copy of the library. A reorder that runs out of room
    /// numbers this many rows again at most.
    /// </summary>
    public const int MaxItems = 10_000;

    /// <summary>The most collections an account may have in a space.</summary>
    public const int MaxPerAccount = 500;

    /// <summary>The most files one change names (as favourites and ratings).</summary>
    public const int MaxFilesPerChange = Marking.MarkTargets.MaxFilesPerChange;

    /// <summary>The most items a page gives.</summary>
    public const int MaxPageSize = 500;

    /// <summary>The most collections a list gives: the account's own, then up to the rest shared by others.</summary>
    public const int MaxListed = 1000;
}
