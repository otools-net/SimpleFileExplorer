using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access.Sharing;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What the guests' routes of public shares take from the container (bound with <c>[AsParameters]</c>; none of it is in
/// the OpenAPI document). All of it is the server's: the share's space is reached through the share
/// (<see cref="SharedScope.Library"/>), never through the request's.
/// </summary>
internal sealed record SharedServices(
    SharedGate Gate,
    PublicShareGuests Guests,
    ShareGates Gates,
    ILogger<SharedGate> Logger,
    HttpContext Context
);
