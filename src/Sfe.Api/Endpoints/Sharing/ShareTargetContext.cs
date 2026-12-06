using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What the checks of a share's target need: the owner's access now, the library, its search, the cap.
/// </summary>
internal sealed record ShareTargetContext(
    AccessState State,
    LibraryPaths Paths,
    FileSearchService Search,
    int MaxItems
);
