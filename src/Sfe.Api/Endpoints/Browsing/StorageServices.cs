using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What the library's space used and free takes from the container (bound with <c>[AsParameters]</c>; none of it is
/// in the OpenAPI document).
/// </summary>
internal sealed record StorageServices(
    LibraryPaths Paths,
    CurrentAccess Current,
    LibraryBrowser Browser,
    TrashChanges Trash,
    StorageUsageCache Cache
);
