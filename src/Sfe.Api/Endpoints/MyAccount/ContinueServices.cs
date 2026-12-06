using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// What the route of the Continue list takes from the container (bound with <c>[AsParameters]</c>; none of it is in
/// the OpenAPI document).
/// </summary>
internal sealed record ContinueServices(
    ContinueList List,
    AccountMarks Marks,
    CurrentAccess Current,
    LibraryPaths Paths,
    ILoggerFactory LoggerFactory
);
