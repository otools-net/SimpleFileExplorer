using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>
/// What the route of the activity takes from the container (bound with <c>[AsParameters]</c>; none of it is in the
/// OpenAPI document).
/// </summary>
internal sealed record ActivityServices(
    ActivityStore Store,
    AccessService Accounts,
    CurrentAccess Current,
    LibraryPaths Paths
);
