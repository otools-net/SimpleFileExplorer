using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>What the routes of <see cref="PasskeyEndpoints"/> use (bound with <c>[AsParameters]</c>).</summary>
internal sealed record PasskeySignInServices(
    HttpContext Context,
    PendingPasskeys Pending,
    PasskeyStore Store,
    SignInThrottle Throttle,
    AccessService Accounts
);
