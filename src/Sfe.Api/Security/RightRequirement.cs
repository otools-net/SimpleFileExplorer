using Microsoft.AspNetCore.Authorization;

namespace Otools.Net.Sfe.Api.Security;

/// <summary>A route's need for one of some rights.</summary>
/// <param name="AnyOf">The rights, any of which lets the request through.</param>
public sealed record RightRequirement(IReadOnlyList<string> AnyOf) : IAuthorizationRequirement;
