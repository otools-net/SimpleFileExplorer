using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.FileTracking;

namespace Otools.Net.Sfe.Api.Endpoints.Scanning;

/// <summary>Similar pictures: compared, listed, and a picture removed in favour of one that looks alike.</summary>
public static class SimilarPictureEndpoints
{
    private const string FindDescription =
        "Only groups with a picture in `path` or below are listed. Each picture's `match` is how alike its hash and "
        + "the first picture's are, in percent of their 64 bits. Pass the `next` value of a page as `after` to get the "
        + "next one; the first page also carries totals. Carries the comparison's status: start one with "
        + "`POST /api/similar-pictures`.";

    private const string RemoveDescription =
        "Both pictures must be in one group of the last comparison; their bytes are not compared (they differ). Paths "
        + "leading to the same file (folder links) are refused. 409 when turned off "
        + "(`FileTracking:Duplicates:AllowRemove`) or when the file cannot be deleted.";

    /// <summary>Maps the similar pictures' routes.</summary>
    public static RouteGroupBuilder MapSimilarPictureEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/similar-pictures", FindAsync)
            .RequireRight(Rights.SimilarVideos)
            .FolderScoped("404 for a scope the subject doesn't see; only the pictures it sees, groups of two or more")
            .WithName("FindSimilarPictures")
            .WithTags("File tracking")
            .WithSummary(
                "Groups of pictures that look alike but have other bytes (other size, quality or format, slightly "
                    + "cropped), from the last comparison."
            )
            .WithDescription(FindDescription);

        api.MapPost("/similar-pictures", (SimilarPictureFinder finder) =>
            {
                finder.TryStart();
                return TypedResults.Accepted("similar-pictures", finder.Status);
            })
            .RequireRight(Rights.SimilarVideos)
            .WithName("ComparePictures")
            .WithTags("File tracking")
            .WithSummary(
                "Compares the hashes of the indexed pictures in the background (made from their thumbnails by the "
                    + "\"Hash pictures\" task); does nothing while a comparison runs."
            );

        api.MapPost("/similar-pictures/remove", RemoveAsync)
            .RequireRight(Rights.RemoveDuplicates)
            .FolderScoped(
                "tracking.duplicatesRemove at the picture deleted (its folder must be writable), seeing the one kept"
            )
            .WithName("RemoveSimilarPicture")
            .WithTags("File tracking")
            .WithSummary("Deletes a picture from the disk after adding its tags to a similar picture that is kept.")
            .WithDescription(RemoveDescription);
        return api;
    }

    private static async Task<Results<Ok<SimilarPictureResults>, ValidationProblem, NotFound>> FindAsync(
        [AsParameters] FileTrackingServices services,
        SimilarPictureFinder finder,
        [AsParameters] TrackingPageQuery query,
        CancellationToken cancellationToken
    )
    {
        var (paths, _, _, current) = services;
        var (path, after, limit) = query;
        var state = await current.GetAsync();
        if (state.At(paths, path) is not { IsVisible: true })
            return TypedResults.NotFound();
        if (await finder.FindAsync(path, after, limit, cancellationToken, state.Visible()) is not { } results)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["path"] = ["This is not a folder of the library, or the page is from an older comparison."],
                }
            );
        }

        if (state.Access.FolderPolicy.IsUnrestricted)
            return TypedResults.Ok(results);
        return TypedResults.Ok(
            results with
            {
                Groups =
                [
                    .. results
                        .Groups.Select(g =>
                            g with
                            {
                                Pictures = [.. g.Pictures.Where(p => state.Sees(paths, p.File.Path))],
                            }
                        )
                        .Where(g => g.Pictures.Count > 1),
                ],
            }
        );
    }

    private static async Task<
        Results<Ok<RemovedDuplicate>, ValidationProblem, ProblemHttpResult, NotFound, ForbidHttpResult>
    > RemoveAsync(
        [AsParameters] FileTrackingServices services,
        DuplicateRemover remover,
        SimilarPictureFinder finder,
        RemoveDuplicateRequest request,
        CancellationToken cancellationToken
    )
    {
        var (paths, serverFiles, work, current) = services;
        var state = await current.GetAsync();
        // The picture deleted must be in a folder whose files the subject may change; the one kept, one it sees.
        if (!state.Sees(paths, request.Keep ?? string.Empty))
            return TypedResults.NotFound();
        if (state.Check(paths, request.Path, Rights.RemoveDuplicates) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        if (!paths.TryResolve(request.Path, out var removed) || !paths.TryResolve(request.Keep, out var kept))
            return NotGrouped();
        if (FileEndpoints.ProtectedFromWrites(removed, serverFiles, work))
            return TypedResults.Problem(FileEndpoints.ReadOnlyThroughLink, statusCode: StatusCodes.Status403Forbidden);
        if (!finder.AreGrouped(removed, kept))
            return NotGrouped();

        var result = await remover.RemoveSimilarAsync(
            request.Path,
            request.Keep,
            FileEndpoints.Actor(state),
            cancellationToken
        );
        return result.Status switch
        {
            DuplicateRemovalStatus.Removed => TypedResults.Ok(
                new RemovedDuplicate(request.Path!, result.Kept!, result.TrashId)
            ),
            DuplicateRemovalStatus.Invalid => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { [result.Field ?? "path"] = [result.Error!] }
            ),
            _ => TypedResults.Problem(result.Error, statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static ValidationProblem NotGrouped() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["keep"] =
                [
                    "These two pictures are not in one group of the last comparison. Compare the pictures again, "
                        + "then remove the copy from its group.",
                ],
            }
        );
}
