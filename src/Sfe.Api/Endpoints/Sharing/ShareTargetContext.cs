using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What the checks of a share's target need: the owner's access now, the library, its search and collections, the
/// cap.
/// </summary>
internal sealed record ShareTargetContext(AccessState State, ShareTargetServices Services, int MaxItems)
{
    /// <summary>The space's paths.</summary>
    public LibraryPaths Paths => Services.Paths;
}
