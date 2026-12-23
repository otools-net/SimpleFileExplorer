using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What <c>GET api/browse</c> takes from the index (bound with <c>[AsParameters]</c>; none of it is in the OpenAPI
/// document): the files' tags and the asker's marks, the folder's default tags, scan as you go, and the order the
/// asker keeps for the folder.
/// </summary>
internal sealed record BrowseIndex(
    TagService Tags,
    FolderDefaultTags DefaultTags,
    ListingIndexer Indexing,
    AccountMarks Marks,
    FolderOrderService FolderOrders
);
