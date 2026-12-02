using Microsoft.AspNetCore.Authorization;

namespace Otools.Net.Sfe.Api.Security;

public sealed class RightHandler(CurrentAccess current) : AuthorizationHandler<RightRequirement>
{
    /// <inheritdoc/>
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RightRequirement requirement
    )
    {
        var access = await current.GetAsync();
        if (requirement.AnyOf.Any(access.Has))
            context.Succeed(requirement);
    }
}
