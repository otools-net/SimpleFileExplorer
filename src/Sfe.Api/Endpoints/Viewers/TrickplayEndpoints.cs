using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>Trickplay (<c>api/trickplay</c>): a video's frames, the job's state.</summary>
public static class TrickplayEndpoints
{
    private const int DefaultActivityLimit = 100;
    private const int MaxActivityLimit = 1000;

    private static readonly string GetTrickplayStatesDescription = $"""
        Takes up to {TrickplayService.MaxStatePaths} library paths; videos with nothing to do are left out of
        `files`. `running` tells whether the job is busy at all: the client may check less often when not.
        """;

    private const string GetTrickplayDescription = """
        404 when the video has no trickplay yet. A video of the configured folders is then queued, ahead of the
        background pass, unless `queue=false` (a thumbnail preview only shows what exists). Sheets are JPEG
        images; their URL should carry the description's `version` (e.g. `&v=`): they are cached by the browser.
        """;

    /// <summary>Maps the trickplay routes (<c>/trickplay</c>…).</summary>
    public static RouteGroupBuilder MapTrickplayEndpoints(this RouteGroupBuilder api)
    {
        var trickplay = api.MapGroup("/trickplay").WithTags("Trickplay");

        trickplay
            .MapGet("/", (TrickplayService service) => TypedResults.Ok(service.Status))
            .RequireRight(Rights.ManageTrickplay, Rights.TrickplaySettings)
            .WithName("GetTrickplayStatus")
            .WithSummary("State of the background trickplay generation.");

        trickplay
            .MapPost("/", Check)
            .RequireRight(Rights.ManageTrickplay)
            .WithName("CheckTrickplay")
            .WithSummary("Looks for videos without trickplay in the configured folders now.");

        trickplay
            .MapGet("/activity", (TrickplayService service, int? limit) =>
                TypedResults.Ok(service.GetActivity(Math.Clamp(limit ?? DefaultActivityLimit, 1, MaxActivityLimit)))
            )
            .RequireRight(Rights.ManageTrickplay)
            .WithName("GetTrickplayActivity")
            .WithSummary(
                "Videos being processed, the first waiting ones (`limit`, default 100) and the last ones finished."
            );

        trickplay
            .MapPost("/states", StatesAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("videos the subject may not view are left out")
            .WithName("GetTrickplayStates")
            .WithSummary("Which of the given videos are waiting for their trickplay or being processed.")
            .WithDescription(GetTrickplayStatesDescription);

        trickplay
            .MapGet("/files/{**path}", GetAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the video")
            .WithName("GetTrickplay")
            .WithSummary("Trickplay of a video: its description, or one of its sheets with `?sheet=n`.")
            .WithDescription(GetTrickplayDescription);

        return api;
    }

    /// <summary>409 when trickplay is turned off or ffmpeg can't be found (see the status's state).</summary>
    private static Results<Accepted<TrickplayStatus>, Conflict<TrickplayStatus>> Check(TrickplayService service) =>
        service.RequestPass()
            ? TypedResults.Accepted(ApiRoutes.Location("trickplay"), service.Status)
            : TypedResults.Conflict(service.Status);

    private static async Task<Results<Ok<TrickplayStates>, ValidationProblem>> StatesAsync(
        TrickplayService service,
        LibraryPaths libraryPaths,
        CurrentAccess current,
        TrickplayStatesRequest? request
    )
    {
        var paths = request?.Paths ?? [];
        if (paths.Count > TrickplayService.MaxStatePaths)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = [$"At most {TrickplayService.MaxStatePaths} paths."] }
            );
        }

        var state = await current.GetAsync();
        if (!state.Access.FolderPolicy.IsUnrestricted)
            paths = [.. paths.Where(p => state.Check(libraryPaths, p, Rights.ViewFiles) == PathVerdict.Allowed)];
        return TypedResults.Ok(
            new TrickplayStates(service.Status.State == TrickplayState.Running, service.GetStates(paths))
        );
    }

    private static async Task<Results<Ok<TrickplayManifest>, PhysicalFileHttpResult, NotFound>> GetAsync(
        [AsParameters] TrickplayServices services,
        HttpContext context,
        string path,
        int? sheet = null,
        bool queue = true
    )
    {
        var (service, paths, current) = services;
        if ((await current.GetAsync()).Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return TypedResults.NotFound();
        if (sheet is null)
            return service.Get(path, queue) is { } manifest ? TypedResults.Ok(manifest) : TypedResults.NotFound();

        var file = service.GetSheet(path, sheet.Value);
        if (file is null)
            return TypedResults.NotFound();

        // Unlike thumbnails, sheets can be cached: a regenerated trickplay has a new version, hence new URLs.
        context.Response.Headers[HeaderNames.CacheControl] = "private, max-age=604800";
        return TypedResults.PhysicalFile(file, "image/jpeg", lastModified: File.GetLastWriteTimeUtc(file));
    }
}
