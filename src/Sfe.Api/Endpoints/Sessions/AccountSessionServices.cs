using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// What the routes of another account's sessions take from the container and the request (bound with
/// <c>[AsParameters]</c>; none of it is in the OpenAPI document).
/// </summary>
internal sealed record AccountSessionServices(HttpContext Context, AccessService Accounts, CurrentAccess Current);
