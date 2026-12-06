using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// How far the signed-in account played the library's files, and which it watched (agents/docs/features/
/// watched-and-resume.md).
/// </summary>
public static class PlaybackEndpoints
{
    private const string ReportDescription = """
        The player calls it about every 15 seconds while a video or an audio file plays, and when it pauses or is left.
        Reports of one file closer together than 5 seconds are not written, unless they finish it. A file stopped in its
        last 30 seconds or its last 5 % (whichever is longer), past its middle, counts as watched, as one played to its
        end; it stays so until marked as unwatched. The PDF and EPUB readers report the same way: a PDF's page and
        pages, a book's percentage read (of 100) and its place (a CFI); a document counts as read once its last page is
        reached. Listings and searches then give `playback` on each file, and the search terms `watched:yes` and
        `watched:no` (or `read:yes` and `read:no`) find them. Files of the library only, not of connections.
        """;

    private static readonly string WatchedDescription = $"""
        Marks up to {MarkTargets.MaxFilesPerChange} files as watched (from the start: nothing to go on from), or forgets
        how far they were played. A file the account may not mark fails the whole change, as a file that isn't there
        does.
        """;

    /// <summary>Maps the routes of the account's playback (<c>/me/playback</c>).</summary>
    public static RouteGroupBuilder MapPlaybackEndpoints(this RouteGroupBuilder api)
    {
        var playback = api.MapGroup("/me/playback").WithTags("Playback").RequireRight(Rights.Playback);

        playback
            .MapPut("/", ReportAsync)
            .FolderScoped("account.playback at the file")
            .WithName("ReportPlayback")
            .WithSummary("Keeps where the account is in a video, an audio file, a PDF or a book.")
            .WithDescription(ReportDescription);

        playback
            .MapPut("/batch", SetWatchedAsync)
            .FolderScoped("account.playback at every file, else nothing changes")
            .WithName("SetWatched")
            .WithSummary("Marks files as watched or unwatched for the account.")
            .WithDescription(WatchedDescription);

        return api;
    }

    private static async Task<Results<Ok<PlaybackView>, NotFound, ValidationProblem, ForbidHttpResult>> ReportAsync(
        PlaybackService service,
        CurrentAccess current,
        LibraryPaths paths,
        PlaybackInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (input.Path is not { } path || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.Playback))
            return TypedResults.NotFound();
        if (Invalid(input) is { } problem)
            return problem;

        var report = new PlaybackReport(path, input.Position!.Value, input.Duration, input.Ended ?? false, input.Place);
        var result = await service.ReportAsync(user.Id, report, cancellationToken);
        if (result.Files is not [var file])
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(file);
    }

    private static async Task<
        Results<Ok<IReadOnlyList<PlaybackView>>, ValidationProblem, ForbidHttpResult>
    > SetWatchedAsync(
        PlaybackService service,
        CurrentAccess current,
        LibraryPaths paths,
        WatchedInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var requested = input.Paths ?? [];
        if (!state.AllowsAll(paths, requested, Rights.Playback))
            return MarkRoutes.NotAllFiles();
        if (input.Watched is not { } watched)
        {
            return Problem(
                "watched",
                "Say whether the files are watched: true marks them as watched, and false forgets how far they were "
                    + "played."
            );
        }

        var result = await service.SetWatchedAsync(user.Id, new WatchedChange(requested, watched), cancellationToken);
        if (result.Files is not { } files)
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(files);
    }

    /// <summary>A position that is missing, negative or not a number; a length that is not a positive number.</summary>
    private static ValidationProblem? Invalid(PlaybackInput input)
    {
        if (input.Position is not { } position || !double.IsFinite(position) || position < 0)
            return Problem("position", "Give the position in seconds from the start: 0 or more.");
        if (input.Duration is { } duration && (!double.IsFinite(duration) || duration <= 0))
            return Problem("duration", "Give the length in seconds, more than 0, or leave it out.");
        if (input.Place is { Length: > PlaybackState.MaxPlaceLength })
            return Problem("place", $"Give a place of {PlaybackState.MaxPlaceLength} characters or fewer.");
        return null;
    }

    private static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
