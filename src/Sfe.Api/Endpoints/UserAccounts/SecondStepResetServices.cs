using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// What resetting another account's second step takes from the container and the request (bound with
/// <c>[AsParameters]</c>; none of it is in the OpenAPI document).
/// </summary>
internal sealed record SecondStepResetServices(HttpContext Context, SecondSteps Steps, AccessService Accounts);
