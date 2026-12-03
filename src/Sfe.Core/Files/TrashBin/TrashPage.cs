using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>A page of the trash, newest first.</summary>
/// <param name="Items">The entries of the page.</param>
/// <param name="HasMore">There are entries after this page.</param>
/// <param name="Next">The <c>before</c> of the next page; null on the last.</param>
/// <param name="RetentionDays">Days things stay in the trash (<see cref="TrashOptions.RetentionDays"/>); 0 = until
/// emptied.</param>
/// <param name="Size">What the whole trash holds: on the first page, for those who see all of it; else null.</param>
public sealed record TrashPage(
    IReadOnlyList<TrashItem> Items,
    bool HasMore,
    int? Next,
    int RetentionDays,
    TrashSize? Size = null
);
