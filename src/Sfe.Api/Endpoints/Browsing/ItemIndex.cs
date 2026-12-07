using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What a route answering one item (a rename, an upload, a restore, the properties…) adds to it from the index, as
/// listings show it: its tags, rating and the asker's marks. Bound with <c>[AsParameters]</c> (none of it is in the
/// OpenAPI document); its names are its own, as the route's other <c>[AsParameters]</c> records may hold the same
/// services (a <c>Current</c>, a <c>Logger</c>).
/// </summary>
internal sealed record ItemIndex(
    TagService IndexTags,
    AccountMarks IndexMarks,
    Core.Notes.FileNoteViews IndexNotes,
    CurrentAccess Asker,
    ILogger<ItemIndex> IndexLogger
)
{
    /// <summary>The item with what the index knows of it and the asker's marks (favourite, playback).</summary>
    public async Task<LibraryItem> AttachAsync(LibraryItem item, CancellationToken cancellationToken)
    {
        var indexed = (await IndexTags.AttachIndexDataAsync([item], cancellationToken))[0];
        var state = await Asker.GetAsync();
        var items = await ListingMarks.AttachAsync(IndexMarks, state, [indexed], IndexLogger, cancellationToken);
        return items[0];
    }
}
