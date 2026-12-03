using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Connections.SignIns;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>What the sign-in routes use (bound with <c>[AsParameters]</c>).</summary>
internal sealed record SignInServices(HttpRequest Request, CurrentAccess Current, ConnectionSignInFlow Flow);
