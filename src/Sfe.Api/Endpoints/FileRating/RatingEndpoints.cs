using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.FileRating;

/// <summary>
/// The ratings of files, one per file for the whole space (agents/docs/features/favourites-and-ratings.md).
/// </summary>
public static class RatingEndpoints
{
    private const string RateDescription = """
        A file has one rating, which everyone in the space sees. Listings and searches give `rating` on each file
        that has one, to anyone who sees the file, and the search terms `rating:4`, `rating:>=4` and `rating:none`
        find them; a search can also be sorted by `rating`. Files of the library only, not of connections. A file
        not indexed yet is indexed (its folder only) first.
        """;

    private static readonly string RateManyDescription = $"""
        The same rating for up to {MarkTargets.MaxFilesPerChange} files; a file the subject may not rate fails the
        whole change, as a file that isn't there does.
        """;

    /// <summary>Maps the routes of ratings (<c>/file-ratings</c>).</summary>
    public static RouteGroupBuilder MapRatingEndpoints(this RouteGroupBuilder api)
    {
        var ratings = api.MapGroup("/file-ratings").WithTags("Ratings").RequireRight(Rights.RateFiles);

        ratings
            .MapPut("/", RateAsync)
            .FolderScoped("files.rate at the file")
            .WithName("RateFile")
            .WithSummary("Gives a file a rating of one to five stars, or takes it away.")
            .WithDescription(RateDescription);

        ratings
            .MapPut("/batch", RateManyAsync)
            .FolderScoped("files.rate at every file, else nothing changes")
            .WithName("RateFiles")
            .WithSummary("Gives files a rating of one to five stars, or takes it away.")
            .WithDescription(RateManyDescription);

        return api;
    }

    private static async Task<Results<Ok<RatingView>, NotFound, ValidationProblem>> RateAsync(
        RatingService service,
        CurrentAccess current,
        LibraryPaths paths,
        RatingInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (input.Path is not { } path || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.RateFiles))
            return TypedResults.NotFound();
        if (input.Rating is not { } rating)
            return MarkRoutes.RatingMissing();

        var result = await service.SetAsync(new RatingChange([path], rating), cancellationToken);
        if (result.Files is not [var file])
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(file);
    }

    private static async Task<Results<Ok<IReadOnlyList<RatingView>>, ValidationProblem>> RateManyAsync(
        RatingService service,
        CurrentAccess current,
        LibraryPaths paths,
        RatingsInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        var requested = input.Paths ?? [];
        if (!state.AllowsAll(paths, requested, Rights.RateFiles))
            return MarkRoutes.NotAllFiles();
        if (input.Rating is not { } rating)
            return MarkRoutes.RatingMissing();

        var result = await service.SetAsync(new RatingChange(requested, rating), cancellationToken);
        if (result.Files is not { } files)
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(files);
    }
}
