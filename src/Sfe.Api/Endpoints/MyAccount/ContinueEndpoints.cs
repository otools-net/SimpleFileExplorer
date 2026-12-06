using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// The files the signed-in account started and didn't finish (the dashboard's Continue card,
/// agents/docs/features/watched-and-resume.md).
/// </summary>
public static class ContinueEndpoints
{
    /// <summary>How many files the list gives when the caller doesn't say.</summary>
    public const int DefaultCount = 12;

    private static readonly string Description = $"""
        The video and audio files the account started playing, and the PDFs and books it started reading, that it
        hasn't finished: the latest first, up to `limit` ({DefaultCount} when left out, at most
        {ContinueList.MaxCount}). Each comes with its `playback`. Only files the account still sees and may keep
        playback for; files of connections keep none.
        """;

    /// <summary>Maps <c>GET /me/playback/continue</c>.</summary>
    public static RouteGroupBuilder MapContinueEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/me/playback/continue", ReadAsync)
            .RequireRight(Rights.Playback)
            .FolderScoped("only the files where the account has account.playback")
            .WithTags("Playback")
            .WithName("GetContinueList")
            .WithSummary("The files the account started and didn't finish, the latest first.")
            .WithDescription(Description);
        return api;
    }

    private static async Task<Results<Ok<ContinueListing>, ForbidHttpResult>> ReadAsync(
        [AsParameters] ContinueServices services,
        int? limit,
        CancellationToken cancellationToken
    )
    {
        var (list, marks, current, paths, loggerFactory) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var count = Math.Clamp(limit ?? DefaultCount, 1, ContinueList.MaxCount);
        // More than asked: a file where folder rules leave out the right, or gone since the last scan, is skipped.
        var read = await list.ReadAsync(user.Id, state.Visible(), count * 2, cancellationToken);
        var allowed = state
            .Seen(paths, read)
            .Where(item => MarkRoutes.IsFileAllowed(state, paths, item.Path, Rights.Playback))
            .Take(count)
            .ToList();
        var logger = loggerFactory.CreateLogger(typeof(ContinueEndpoints));
        var items = await ListingMarks.AttachAsync(marks, state, allowed, logger, cancellationToken);
        return TypedResults.Ok(new ContinueListing(items));
    }
}
