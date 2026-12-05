using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>The signed-in account's favourites (agents/docs/features/favourites-and-ratings.md).</summary>
public static class FavouriteEndpoints
{
    private const string FavouriteDescription = """
        Each account has its own favourites. Listings and searches then give `favourite` on each file, and the
        search terms `fav:yes` and `fav:no` find them. Files of the library only, not of connections. A file not
        indexed yet is indexed (its folder only) first.
        """;

    private static readonly string FavouriteManyDescription = $"""
        The same change on up to {MarkTargets.MaxFilesPerChange} files; a file the account may not add to its
        favourites fails the whole change, as a file that isn't there does.
        """;

    /// <summary>Maps the routes of the account's favourites (<c>/me/favourites</c>).</summary>
    public static RouteGroupBuilder MapFavouriteEndpoints(this RouteGroupBuilder api)
    {
        var favourites = api.MapGroup("/me/favourites").WithTags("Favourites").RequireRight(Rights.Favourites);

        favourites
            .MapPut("/", SetAsync)
            .FolderScoped("account.favourites at the file")
            .WithName("SetFavourite")
            .WithSummary("Adds a file to the account's favourites, or takes it out.")
            .WithDescription(FavouriteDescription);

        favourites
            .MapPut("/batch", SetManyAsync)
            .FolderScoped("account.favourites at every file, else nothing changes")
            .WithName("SetFavourites")
            .WithSummary("Adds files to the account's favourites, or takes them out.")
            .WithDescription(FavouriteManyDescription);

        return api;
    }

    private static async Task<Results<Ok<FavouriteView>, NotFound, ValidationProblem, ForbidHttpResult>> SetAsync(
        FavouriteService service,
        CurrentAccess current,
        LibraryPaths paths,
        FavouriteInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (input.Path is not { } path || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.Favourites))
            return TypedResults.NotFound();
        if (input.Favourite is not { } favourite)
            return MarkRoutes.FavouriteMissing();

        var result = await service.SetAsync(user.Id, new FavouriteChange([path], favourite), cancellationToken);
        if (result.Files is not [var file])
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(file);
    }

    private static async Task<
        Results<Ok<IReadOnlyList<FavouriteView>>, ValidationProblem, ForbidHttpResult>
    > SetManyAsync(
        FavouriteService service,
        CurrentAccess current,
        LibraryPaths paths,
        FavouritesInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var requested = input.Paths ?? [];
        if (!state.AllowsAll(paths, requested, Rights.Favourites))
            return MarkRoutes.NotAllFiles();
        if (input.Favourite is not { } favourite)
            return MarkRoutes.FavouriteMissing();

        var result = await service.SetAsync(user.Id, new FavouriteChange(requested, favourite), cancellationToken);
        if (result.Files is not { } files)
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(files);
    }
}
