using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.Quotas;
using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// Storage limits of the home folders (agents/docs/features/quotas.md): what each account's home folder holds, its
/// limit, the space's default, and a count again from the index. A space's administrators manage their space; server
/// administrators any space with <c>tenant</c>.
/// </summary>
public static class QuotaEndpoints
{
    /// <summary>The largest limit that can be typed: a petabyte.</summary>
    public const long MaxMegabytes = 1024L * 1024 * 1024;

    private const string ListDescription =
        "Each account of the space with its home folder, what the folder holds (counted from the index, so files "
        + "that SFE hasn't indexed yet don't count; the trash doesn't count) and the limit that applies to it. "
        + AccessEndpoints.TenantParameter;

    /// <summary>Maps <c>/access/quotas</c> and <c>/me/quota</c>.</summary>
    public static RouteGroupBuilder MapQuotaEndpoints(this RouteGroupBuilder api)
    {
        var quotas = api.MapGroup("/access/quotas").WithTags("Access").RequireRight(Rights.ManageMembers);

        quotas
            .MapGet("/", ListAsync)
            .WithName("GetQuotas")
            .WithSummary("The storage of the space's accounts: home folders, use and limits.")
            .WithDescription(ListDescription);

        quotas
            .MapPut("/default", SetDefaultAsync)
            .WithName("SetDefaultQuota")
            .WithSummary("Sets the storage limit of each home folder of the space, unless an account has its own.")
            .WithDescription(AccessEndpoints.TenantParameter);

        quotas
            .MapPut("/{userId:int}", SetLimitAsync)
            .WithName("SetQuota")
            .WithSummary("Sets an account's own storage limit in the space (null: the space's default; 0: none).")
            .WithDescription(AccessEndpoints.TenantParameter);

        quotas
            .MapPost("/count", CountAgainAsync)
            .WithName("CountQuotas")
            .WithSummary("Counts every home folder of the space again from the index, in the background.")
            .WithDescription(AccessEndpoints.TenantParameter);

        api.MapGet("/me/quota", OwnAsync)
            .WithTags("Home folder")
            .RequireRight(Rights.Browse)
            .WithName("GetOwnQuota")
            .WithSummary("The signed-in account's home folder in the space, what it holds and its storage limit.");

        return api;
    }

    private static async Task<Results<Ok<QuotaList>, NotFound>> ListAsync(
        CurrentAccess current,
        StorageQuotas quotas,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        if (AccessEndpoints.SpaceOf(await current.GetAsync(), tenant) is not { } space)
            return TypedResults.NotFound();
        return TypedResults.Ok(await ListOfAsync(quotas, space, cancellationToken));
    }

    private static async Task<Results<Ok<QuotaList>, NotFound, ValidationProblem>> SetDefaultAsync(
        CurrentAccess current,
        StorageQuotas quotas,
        QuotaDefaultInput input,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        if (AccessEndpoints.SpaceOf(await current.GetAsync(), tenant) is not { } space)
            return TypedResults.NotFound();
        if (Invalid(input.Megabytes, "megabytes") is { } invalid)
            return invalid;
        if (!await quotas.SetDefaultAsync(space, input.Megabytes is > 0 ? input.Megabytes : null, cancellationToken))
            return TypedResults.NotFound();
        return TypedResults.Ok(await ListOfAsync(quotas, space, cancellationToken));
    }

    private static async Task<Results<Ok<QuotaView>, NotFound, ValidationProblem>> SetLimitAsync(
        [AsParameters] QuotaServices services,
        int userId,
        QuotaLimitInput input,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        var quotas = services.Quotas;
        if (AccessEndpoints.SpaceOf(await services.Current.GetAsync(), tenant) is not { } space)
            return TypedResults.NotFound();
        if (Invalid(input.LimitMegabytes, "limitMegabytes") is { } invalid)
            return invalid;
        if (await quotas.OfAsync(space, userId, cancellationToken) is null)
            return TypedResults.NotFound();
        await quotas.SetLimitAsync(space, userId, input.LimitMegabytes, cancellationToken);
        return await quotas.OfAsync(space, userId, cancellationToken) is { } view
            ? TypedResults.Ok(view)
            : TypedResults.NotFound();
    }

    private static async Task<Results<Accepted, NotFound>> CountAgainAsync(
        CurrentAccess current,
        StorageQuotas quotas,
        CancellationToken cancellationToken,
        int? tenant = null
    )
    {
        if (AccessEndpoints.SpaceOf(await current.GetAsync(), tenant) is not { } space)
            return TypedResults.NotFound();
        await quotas.CountAgainAsync(space, cancellationToken);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Ok<OwnQuota>> OwnAsync(
        CurrentAccess current,
        StorageQuotas quotas,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (
            state.User is not { } user
            || await quotas.OfAsync(state.TenantId, user.Id, cancellationToken) is not { } view
        )
        {
            return TypedResults.Ok(new OwnQuota(null, null, null));
        }
        return TypedResults.Ok(new OwnQuota(view.Home, view.Home is null ? null : view.UsedBytes, view.LimitBytes));
    }

    private static async Task<QuotaList> ListOfAsync(StorageQuotas quotas, int space, CancellationToken token) =>
        new(await quotas.DefaultAsync(space, token), await quotas.ListAsync(space, token));

    private static ValidationProblem? Invalid(long? megabytes, string field) =>
        megabytes is < 0 or > MaxMegabytes
            ? TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    [field] = [$"Type a number of megabytes from 0 to {MaxMegabytes:N0}."],
                }
            )
            : null;
}

/// <summary>What the storage limits' routes take from the container (bound with <c>[AsParameters]</c>).</summary>
internal sealed record QuotaServices(CurrentAccess Current, StorageQuotas Quotas);
