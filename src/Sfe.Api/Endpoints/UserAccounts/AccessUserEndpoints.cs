using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using static Otools.Net.Sfe.Api.Endpoints.UserAccounts.AccessEndpoints;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// The accounts of a space (routes of <see cref="AccessEndpoints"/>).
/// </summary>
internal static class AccessUserEndpoints
{
    private const string UpdateUserDescription = """
        Server administrators replace every group of the account (`groupIds`: those of all its spaces). A
        space's administrator changes only the account's groups in that space, unless the account belongs to
        that space alone and is no server administrator.
        """;

    /// <summary>The accounts of a space.</summary>
    internal static void MapUsers(RouteGroupBuilder access)
    {
        access
            .MapGet("/users", GetUsersAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .WithName("GetUsers")
            .WithSummary("Accounts: every one for server administrators (`all=true`), else those of the space.")
            .WithDescription(TenantParameter);

        access
            .MapPost("/users", CreateUserAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .WithName("CreateUser")
            .WithSummary("Creates a local account.")
            .WithDescription(
                "A space's administrator can only put it in that space's groups, and cannot make server administrators."
            );

        access
            .MapPut("/users/{id:int}", UpdateUserAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .WithName("UpdateUser")
            .WithSummary("Changes an account (a new password or status ends its sessions).")
            .WithDescription(UpdateUserDescription);

        access
            .MapPost("/users/{id:int}/sign-out", SignOutEverywhereEndpoints.SignOutUserAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .SessionOnly()
            .WithName("SignOutUser")
            .WithSummary("Ends every session of an account, as a new password would; its access tokens stay.")
            .WithDescription(
                "Who may: as for its password (a space's administrator only for an account of that space alone, never "
                    + "a server administrator's). The caller's own session is renewed when it is theirs."
            );

        access
            .MapDelete("/users/{id:int}", DeleteUserAsync)
            .RequireRight(Rights.ManageMembers, Rights.ManageUsers)
            .WithName("DeleteUser")
            .WithSummary("Deletes an account, or (for a space's administrator) takes it out of the space.");
    }

    private static async Task<Results<Ok<IReadOnlyList<UserInfo>>, NotFound>> GetUsersAsync(
        AccessService accounts,
        CurrentAccess current,
        CancellationToken cancellationToken,
        bool all = false,
        int? tenant = null
    )
    {
        var state = await current.GetAsync();
        if (all && state.Has(Rights.ManageUsers))
            return TypedResults.Ok(await accounts.GetUsersAsync(null, cancellationToken));
        return SpaceOf(state, tenant) is { } space
            ? TypedResults.Ok(await accounts.GetUsersAsync(space, cancellationToken))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Created<UserInfo>, ValidationProblem, ProblemHttpResult>> CreateUserAsync(
        AccessService accounts,
        CurrentAccess current,
        UserInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        var serverWide = state.Has(Rights.ManageUsers);
        if (!serverWide && input.GroupIds is not { Count: > 0 })
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["groupIds"] = ["Put the account in at least one group of the space."],
                }
            );
        }

        var result = await accounts.CreateUserAsync(
            serverWide ? input : input with { IsServerAdmin = false },
            serverWide ? null : state.TenantId,
            cancellationToken
        );
        return result.Status switch
        {
            AccessStatus.Ok => TypedResults.Created(
                ApiRoutes.Location($"access/users/{result.Value!.Id}"),
                result.Value
            ),
            AccessStatus.Invalid => TypedResults.ValidationProblem(result.Errors!),
            _ => TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<Results<Ok<UserInfo>, ValidationProblem, NotFound, ProblemHttpResult>> UpdateUserAsync(
        HttpContext context,
        AccessService accounts,
        int id,
        UserInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await context.RequestServices.GetRequiredService<CurrentAccess>().GetAsync();
        if (await accounts.GetUserAsync(id, cancellationToken) is not { } target)
            return TypedResults.NotFound();

        AccessResult<UserInfo> result;
        if (state.Has(Rights.ManageUsers))
        {
            result = await accounts.UpdateUserAsync(id, input, null, cancellationToken);
        }
        else if (!IsInTenant(target, state.TenantId))
        {
            return TypedResults.NotFound();
        }
        else if (OwnedBy(target, state.TenantId))
        {
            result = await accounts.UpdateUserAsync(id, input, state.TenantId, cancellationToken);
        }
        else
        {
            // Shared with other spaces (or a server administrator): only its groups here are this space's business.
            var kept = new UserInput(
                target.UserName,
                target.DisplayName,
                null,
                target.Kind,
                target.IsServerAdmin,
                target.Disabled,
                input.GroupIds
            );
            result = await accounts.UpdateUserAsync(id, kept, state.TenantId, cancellationToken);
        }

        // A new password, status or kind renewed the stamp: its sessions' rows go too (the list stays true). Only what
        // was applied counts: a space's administrator changes only the groups of a shared account.
        var passwordSet =
            input.Password is not null && (state.Has(Rights.ManageUsers) || OwnedBy(target, state.TenantId));
        if (
            result.Status == AccessStatus.Ok
            && (passwordSet || result.Value!.Disabled != target.Disabled || result.Value.Kind != target.Kind)
        )
        {
            var kept = state.User?.Id == id ? context.User.SessionId() : null;
            await context.RequestServices.GetRequiredService<SessionRows>().EndAllAsync(id, kept, cancellationToken);
        }
        if (result.Status == AccessStatus.Ok)
        {
            AccountEmailChanges.Report(context, target, result.Value!, state.User?.UserName);
            if (passwordSet && state.User?.Id != id)
                AccountNotices.PasswordSet(context, result.Value!);
        }

        return result.Status switch
        {
            AccessStatus.Ok => TypedResults.Ok(result.Value!),
            AccessStatus.Invalid => TypedResults.ValidationProblem(result.Errors!),
            AccessStatus.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteUserAsync(
        AccessService accounts,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (await accounts.GetUserAsync(id, cancellationToken) is not { } target)
            return TypedResults.NotFound();
        if (state.User?.Id == id)
        {
            return TypedResults.Problem(
                "You cannot delete your own account.",
                statusCode: StatusCodes.Status409Conflict
            );
        }

        if (!state.Has(Rights.ManageUsers))
        {
            if (!IsInTenant(target, state.TenantId))
                return TypedResults.NotFound();
            if (!OwnedBy(target, state.TenantId))
            {
                // Out of this space only: its other spaces keep it.
                var left = new UserInput(
                    target.UserName,
                    target.DisplayName,
                    null,
                    target.Kind,
                    target.IsServerAdmin,
                    target.Disabled,
                    []
                );
                var removed = await accounts.UpdateUserAsync(id, left, state.TenantId, cancellationToken);
                return removed.Status == AccessStatus.Ok
                    ? TypedResults.NoContent()
                    : TypedResults.Problem(removed.Problem, statusCode: StatusCodes.Status409Conflict);
            }
        }

        var result = await accounts.DeleteUserAsync(id, cancellationToken);
        return result.Status switch
        {
            AccessStatus.Ok => TypedResults.NoContent(),
            AccessStatus.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }
}
