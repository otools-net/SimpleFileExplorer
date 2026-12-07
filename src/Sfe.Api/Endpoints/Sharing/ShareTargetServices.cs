using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a new share's target is checked with, from the session's space (bound with <c>[AsParameters]</c>; none of it
/// is in the OpenAPI document).
/// </summary>
internal sealed record ShareTargetServices(LibraryPaths Paths, FileSearchService Search, CollectionStore Collections);
