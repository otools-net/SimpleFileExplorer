using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What the details route takes from the container besides the properties' services (bound with
/// <c>[AsParameters]</c>; none of it is in the OpenAPI document).
/// </summary>
internal sealed record FileDetailsServices(
    LibraryBrowser Browser,
    PreviousVersions Versions,
    PublicShareCounts Shares,
    PhotoPropertyReads Photos
);
