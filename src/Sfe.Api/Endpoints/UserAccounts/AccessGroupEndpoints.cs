using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using static Otools.Net.Sfe.Api.Endpoints.UserAccounts.AccessEndpoints;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// The groups of a space and their rights (routes of <see cref="AccessEndpoints"/>).
/// </summary>
internal static class AccessGroupEndpoints
{
    private static readonly string UpdateGroupDescription = $"""
        The Guests group cannot get a right guests may never have. Only server administrators add accounts that
        are in none of the space's groups yet. {TenantParameter}
        """;

    /// <summary>The groups of a space.</summary>
    internal static void MapGroups(RouteGroupBuilder access)
    {
        access
            .MapGet("/groups", GetGroupsAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .WithName("GetGroups")
            .WithSummary(
                "The groups of the space, with their rights and members; those of every space with `all=true` (server "
                    + "administrators)."
            )
            .WithDescription(TenantParameter);

        access
            .MapPost("/groups", CreateGroupAsync)
            .RequireRight(Rights.ManageMembers)
            .WithName("CreateGroup")
            .WithSummary("Creates a group in the space.")
            .WithDescription(TenantParameter);

        access
            .MapPut("/groups/{id:int}", UpdateGroupAsync)
            .RequireRight(Rights.ManageMembers)
            .WithName("UpdateGroup")
            .WithSummary("Changes a group's name, directory group, rights and members.")
            .WithDescription(UpdateGroupDescription);

        access
            .MapDelete("/groups/{id:int}", DeleteGroupAsync)
            .RequireRight(Rights.ManageMembers)
            .WithName("DeleteGroup")
            .WithSummary("Deletes a group (not a built-in one).")
            .WithDescription(TenantParameter);
    }

    private static async Task<Results<Ok<IReadOnlyList<GroupInfo>>, NotFound>> GetGroupsAsync(
        AccessService accounts,
        CurrentAccess current,
        CancellationToken cancellationToken,
        bool all = false,
        int? tenant = null
    )
    {
        var state = await current.GetAsync();
        // The account editor of server administrators offers the groups of every space.
        if (all && state.Has(Rights.ManageUsers))
            return TypedResults.Ok(await accounts.GetGroupsAsync(null, cancellationToken));
        return SpaceOf(state, tenant) is { } space && (space != state.TenantId || state.Has(Rights.ManageMembers))
            ? TypedResults.Ok(await accounts.GetGroupsAsync(space, cancellationToken))
            : TypedResults.NotFound();
    }

    private static async Task<
        Results<Created<GroupInfo>, ValidationProblem, NotFound, ProblemHttpResult>
    > CreateGroupAsync(
        AccessService accounts,
        CurrentAccess current,
        GroupInput input,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        var state = await current.GetAsync();
        return SpaceOf(state, tenant) is not { } space
            ? TypedResults.NotFound()
            : await accounts.CreateGroupAsync(space, input, MembersOfSpaceOnly(state), cancellationToken) switch
            {
                { Status: AccessStatus.Ok } ok => TypedResults.Created(
                    ApiRoutes.Location($"access/groups/{ok.Value!.Id}"),
                    ok.Value
                ),
                { Status: AccessStatus.Invalid } invalid => TypedResults.ValidationProblem(invalid.Errors!),
                { Status: AccessStatus.NotFound } => TypedResults.NotFound(),
                var other => TypedResults.Problem(other.Problem, statusCode: StatusCodes.Status409Conflict),
            };
    }

    private static async Task<Results<Ok<GroupInfo>, ValidationProblem, NotFound, ProblemHttpResult>> UpdateGroupAsync(
        [AsParameters] AccessServices services,
        int id,
        GroupInput input,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        var (accounts, current) = services;
        var state = await current.GetAsync();
        return SpaceOf(state, tenant) is not { } space
            ? TypedResults.NotFound()
            : await accounts.UpdateGroupAsync(space, id, input, MembersOfSpaceOnly(state), cancellationToken) switch
            {
                { Status: AccessStatus.Ok } ok => TypedResults.Ok(ok.Value!),
                { Status: AccessStatus.Invalid } invalid => TypedResults.ValidationProblem(invalid.Errors!),
                { Status: AccessStatus.NotFound } => TypedResults.NotFound(),
                var other => TypedResults.Problem(other.Problem, statusCode: StatusCodes.Status409Conflict),
            };
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteGroupAsync(
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken,
        int? tenant = null
    ) =>
        SpaceOf(await current.GetAsync(), tenant) is not { } space
            ? TypedResults.NotFound()
            : await accounts.DeleteGroupAsync(space, id, cancellationToken) switch
            {
                { Status: AccessStatus.Ok } => TypedResults.NoContent(),
                { Status: AccessStatus.NotFound } => TypedResults.NotFound(),
                var other => TypedResults.Problem(other.Problem, statusCode: StatusCodes.Status409Conflict),
            };
}
