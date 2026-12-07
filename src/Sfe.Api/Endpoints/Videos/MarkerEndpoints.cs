using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Videos;

namespace Otools.Net.Sfe.Api.Endpoints.Videos;

/// <summary>The moments marked in videos (<c>api/videos/markers</c>, agents/docs/features/video-markers.md).</summary>
public static class MarkerEndpoints
{
    private static readonly string AddMarkerDescription = $"""
        A marker of one's own needs `account.playback` at the video, a shared one (`shared: true`) `files.markers`.
        A video can have {VideoMarkerService.MaxPerVideo} shared markers, and {VideoMarkerService.MaxPerVideo} of each
        account. Markers follow the video when it is renamed or moved in SFE, and go when it is deleted.
        """;

    /// <summary>Maps the routes of markers (<c>/videos/markers</c>).</summary>
    public static RouteGroupBuilder MapMarkerEndpoints(this RouteGroupBuilder api)
    {
        var markers = api.MapGroup("/videos/markers").WithTags("Videos");

        markers
            .MapGet("/", ListAsync)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the video")
            .WithName("GetVideoMarkers")
            .WithSummary("The markers of a video that the caller sees: the shared ones and the caller's own.");

        markers
            .MapPost("/", AddAsync)
            .RequireRight(Rights.Playback, Rights.ShareMarkers)
            .FolderScoped("account.playback (own) or files.markers (shared) at the video, and files.view")
            .WithName("AddVideoMarker")
            .WithSummary("Marks a moment of a video, for the caller or for everyone.")
            .WithDescription(AddMarkerDescription);

        markers
            .MapPatch("/{id:int}", ChangeAsync)
            .RequireRight(Rights.Playback, Rights.ShareMarkers)
            .FolderScoped("as to add it")
            .WithName("ChangeVideoMarker")
            .WithSummary("Moves or renames a marker: one's own, or a shared one with files.markers.");

        markers
            .MapDelete("/{id:int}", RemoveAsync)
            .RequireRight(Rights.Playback, Rights.ShareMarkers)
            .FolderScoped("as to add it")
            .WithName("RemoveVideoMarker")
            .WithSummary("Removes a marker: one's own, or a shared one with files.markers.");

        return api;
    }

    private static async Task<Results<Ok<IReadOnlyList<MarkerView>>, NotFound>> ListAsync(
        [AsParameters] MarkerServices services,
        string path,
        CancellationToken cancellationToken
    )
    {
        var (markers, paths, current) = services;
        var state = await current.GetAsync();
        if (!MarkRoutes.IsFileAllowed(state, paths, path, Rights.ViewFiles) || !paths.TryResolve(path, out var full))
            return TypedResults.NotFound();
        var list = await markers.ListAsync(full, state.User?.Id, cancellationToken);
        return TypedResults.Ok<IReadOnlyList<MarkerView>>([
            .. list.Select(m => MarkerView.Of(m, MayEdit(state, paths, m, path))),
        ]);
    }

    private static async Task<Results<Created<MarkerView>, NotFound, ValidationProblem, ForbidHttpResult>> AddAsync(
        [AsParameters] MarkerServices services,
        MarkerInput input,
        CancellationToken cancellationToken
    )
    {
        var (markers, paths, current) = services;
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var shared = input.Shared ?? false;
        if (input.Path is not { } path || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.ViewFiles))
            return TypedResults.NotFound();
        if (!MarkRoutes.IsFileAllowed(state, paths, path, shared ? Rights.ShareMarkers : Rights.Playback))
            return TypedResults.Forbid();
        if (input.Seconds is null)
            return Problem("seconds", "Give the time of the marker, in seconds from the start.");
        if (Invalid(input.Seconds, input.Label) is { } problem)
            return problem;

        var change = new MarkerChange(input.Seconds, Label(input.Label));
        var (marker, errors) = await markers.AddAsync(path, user.Id, change, shared, cancellationToken);
        if (marker is null)
            return MarkRoutes.Refused(errors);
        return TypedResults.Created(
            ApiRoutes.Location($"videos/markers?path={Uri.EscapeDataString(path)}"),
            MarkerView.Of(marker, true)
        );
    }

    private static async Task<Results<Ok<MarkerView>, NotFound, ValidationProblem, ForbidHttpResult>> ChangeAsync(
        [AsParameters] MarkerServices services,
        int id,
        MarkerUpdate input,
        CancellationToken cancellationToken
    )
    {
        var (markers, paths, current) = services;
        var state = await current.GetAsync();
        if (await markers.FindAsync(id, cancellationToken) is not var (found, path) || !Sees(state, paths, found, path))
            return TypedResults.NotFound();
        if (!MayEdit(state, paths, found, path))
            return TypedResults.Forbid();
        if (Invalid(input.Seconds, input.Label) is { } problem)
            return problem;

        var change = new MarkerChange(input.Seconds, Label(input.Label), RenameTo: input.Label is not null);
        return await markers.ChangeAsync(id, change, cancellationToken) is { } changed
            ? TypedResults.Ok(MarkerView.Of(changed, true))
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> RemoveAsync(
        [AsParameters] MarkerServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var (markers, paths, current) = services;
        var state = await current.GetAsync();
        if (await markers.FindAsync(id, cancellationToken) is not var (found, path) || !Sees(state, paths, found, path))
            return TypedResults.NotFound();
        if (!MayEdit(state, paths, found, path))
            return TypedResults.Forbid();
        return await markers.RemoveAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    /// <summary>The caller sees the marker: a shared one or its own, on a video it may view.</summary>
    private static bool Sees(AccessState state, LibraryPaths paths, VideoMarker marker, string path) =>
        (marker.UserId is null || marker.UserId == state.User?.Id)
        && state.Check(paths, path, Rights.ViewFiles) == PathVerdict.Allowed;

    /// <summary>
    /// One's own marker with <c>account.playback</c> at the video; a shared one with <c>files.markers</c>.
    /// </summary>
    private static bool MayEdit(AccessState state, LibraryPaths paths, VideoMarker marker, string path)
    {
        if (state.User is not { } user)
            return false;
        if (marker.UserId is null)
            return state.Check(paths, path, Rights.ShareMarkers) == PathVerdict.Allowed;
        return marker.UserId == user.Id && state.Check(paths, path, Rights.Playback) == PathVerdict.Allowed;
    }

    private static ValidationProblem? Invalid(double? seconds, string? label)
    {
        if (seconds is { } value && (!double.IsFinite(value) || value < 0))
            return Problem("seconds", "Give the time of the marker in seconds from the start: 0 or more.");
        if (label is not null && label.Trim().Length > VideoMarker.MaxLabelLength)
            return Problem("label", $"Give a name of {VideoMarker.MaxLabelLength} characters or fewer.");
        return null;
    }

    private static string? Label(string? label) => string.IsNullOrWhiteSpace(label) ? null : label.Trim();

    private static ValidationProblem Problem(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
