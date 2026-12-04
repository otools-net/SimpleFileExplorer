using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// The orders the signed-in account keeps for some folders of the library (agents/docs/features/folder-order.md).
/// </summary>
public static class FolderOrderEndpoints
{
    private const string GetDescription = """
        The order the account keeps for the folder `path`, whatever order it lists the other folders in; `order`
        is null when it keeps none. `GET api/v1/browse?folderOrder=true` lists a folder in it.
        """;

    /// <summary>Maps the folder order routes (<c>/me/folder-order</c>).</summary>
    public static RouteGroupBuilder MapFolderOrderEndpoints(this RouteGroupBuilder api)
    {
        var orders = api.MapGroup("/me/folder-order").WithTags("Folder order").RequireRight(Rights.FolderOrder);

        orders
            .MapGet("/", GetAsync)
            .FolderScoped("404 for a folder the subject doesn't see")
            .WithName("GetFolderOrder")
            .WithSummary("The order the signed-in account keeps for a folder.")
            .WithDescription(GetDescription);

        orders
            .MapPut("/", SetAsync)
            .FolderScoped("only a folder the subject sees")
            .WithName("SetFolderOrder")
            .WithSummary("Keeps an order of its own for a folder: name, date modified, size or type.");

        orders
            .MapDelete("/", ClearAsync)
            .FolderScoped("404 for a folder the subject doesn't see")
            .WithName("ClearFolderOrder")
            .WithSummary("Forgets a folder's own order: it is listed in the order of the others again.");

        return api;
    }

    private static async Task<Results<Ok<FolderOrderView>, NotFound, ForbidHttpResult>> GetAsync(
        FolderOrderService service,
        CurrentAccess current,
        LibraryPaths paths,
        CancellationToken cancellationToken,
        string? path = null
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (SeenFolder(path, paths, state) is not { } folder)
            return TypedResults.NotFound();
        var order = await service.GetAsync(user.Id, state.TenantId, folder, cancellationToken);
        return TypedResults.Ok(new FolderOrderView(folder, order));
    }

    private static async Task<Results<Ok<FolderOrderView>, NotFound, ForbidHttpResult, ProblemHttpResult>> SetAsync(
        FolderOrderService service,
        CurrentAccess current,
        LibraryPaths paths,
        FolderOrderInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (
            !Enum.TryParse<SortField>(input.Sort, ignoreCase: true, out var sort)
            || !FolderOrderService.IsFolderSort(sort)
        )
        {
            return TypedResults.Problem(
                "Say the order of the folder: name, modified, size or type.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        if (SeenFolder(input.Path, paths, state) is not { } folder)
            return TypedResults.NotFound();
        var order = await service.SetAsync(
            user.Id,
            state.TenantId,
            folder,
            new ListingOrder(sort, input.Descending),
            cancellationToken
        );
        return TypedResults.Ok(new FolderOrderView(folder, order));
    }

    private static async Task<Results<Ok<FolderOrderView>, NotFound, ForbidHttpResult>> ClearAsync(
        FolderOrderService service,
        CurrentAccess current,
        LibraryPaths paths,
        CancellationToken cancellationToken,
        string? path = null
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (SeenFolder(path, paths, state) is not { } folder)
            return TypedResults.NotFound();
        await service.ClearAsync(user.Id, state.TenantId, folder, cancellationToken);
        return TypedResults.Ok(new FolderOrderView(folder, null));
    }

    /// <summary>The folder <paramref name="path"/> normalised, when it is one the subject sees; else null.</summary>
    private static string? SeenFolder(string? path, LibraryPaths paths, AccessState state) =>
        LibraryPaths.NormalizeRelative(path) is { } folder
        && paths.TryResolve(folder, out var full)
        && Directory.Exists(full)
        && state.At(paths, folder) is { IsVisible: true }
            ? folder
            : null;
}
