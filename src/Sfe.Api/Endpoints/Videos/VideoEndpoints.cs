using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Videos;

namespace Otools.Net.Sfe.Api.Endpoints.Videos;

/// <summary>A video's chapters and tracks (<c>api/videos</c>), for the player.</summary>
public static class VideoEndpoints
{
    private const string GetVideoTracksDescription = """
        Read by ffmpeg when asked, and kept in memory while the file stays the same; empty lists without ffmpeg.
        404 when `path` is not a video of the library the caller may view.
        """;

    /// <summary>Maps the routes of videos (<c>/videos</c>…).</summary>
    public static RouteGroupBuilder MapVideoEndpoints(this RouteGroupBuilder api)
    {
        var videos = api.MapGroup("/videos").WithTags("Videos");

        videos
            .MapGet("/tracks", TracksAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the video; subtitle files the caller may not view are left out")
            .WithName("GetVideoTracks")
            .WithSummary("A video's chapters, sound tracks, subtitle tracks and the subtitle files beside it.")
            .WithDescription(GetVideoTracksDescription);

        return api;
    }

    private static async Task<Results<Ok<VideoDetails>, NotFound>> TracksAsync(
        [AsParameters] VideoServices services,
        string path,
        CancellationToken cancellationToken
    )
    {
        var (reader, paths, current) = services;
        var state = await current.GetAsync();
        if (state.Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return TypedResults.NotFound();
        if (!reader.TryResolve(path, out var fullPath))
            return TypedResults.NotFound();

        var tracks = await reader.ReadAsync(fullPath, cancellationToken);
        var files = SidecarSubtitles
            .Find(path, fullPath)
            .Where(file => state.Check(paths, file, Rights.ViewFiles) == PathVerdict.Allowed)
            .ToList();
        return TypedResults.Ok(
            new VideoDetails(tracks.Duration, tracks.Chapters, tracks.Audio, tracks.Subtitles, files)
        );
    }
}
