using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A share's files, previews and zips (routes of <see cref="SharedEndpoints"/>).</summary>
public static partial class SharedEndpoints
{
    private const string RawDescription = """
        Range requests are supported (seeking in media). Every file is sandboxed, and a type a browser could run is
        always downloaded. `download=true` asks the browser to save it: it needs a share that allows downloads, and
        counts towards its download limit (410 `download-limit` once reached; viewing goes on). Without downloads,
        only what a browser shows by itself (pictures, videos, audio, plain text) is answered (403 `downloads-off`).
        """;

    private const string ZipDescription = """
        The whole share without `path`, else a folder or file of it, written while it is sent. Needs a share that
        allows downloads, and counts one download. An address downloads 2 zips at once, a share 4 (429).
        """;

    private static readonly TimeSpan NoWait = TimeSpan.Zero;

    private static void MapFiles(RouteGroupBuilder shared)
    {
        shared
            .MapGet("/{id:long}/raw", RawAsync)
            .RequireRateLimiting(SharedLimits.Media)
            .NeverRunByPages()
            .WithName("GetPublicShareFile")
            .WithSummary("Streams a file of the share.")
            .WithDescription(RawDescription);
        shared
            .MapGet("/{id:long}/thumbnail", ThumbnailAsync)
            .RequireRateLimiting(SharedLimits.Media)
            .WithName("GetPublicShareThumbnail")
            .WithSummary("JPEG preview of a picture or video of the share.");
        shared
            .MapGet("/{id:long}/zip", ZipAsync)
            .WithName("DownloadPublicShareZip")
            .WithSummary("Downloads the share, or a folder of it, as a zip.")
            .WithDescription(ZipDescription);
    }

    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> RawAsync(
        [AsParameters] SharedServices services,
        long id,
        string? path = null,
        bool download = false
    )
    {
        var (gate, guests, gates, _, context) = services;
        if (await gate.PassedAsync(context, id) is not { } scope || scope.Resolve(path) is not { IsFolder: false } file)
            return SharedProblems.Gone();

        var downloads = download || !LibraryEndpoints.OpensInline(LibraryEndpoints.ContentTypeOf(file.FullPath));
        if (downloads && !scope.MayDownload(file))
            return SharedProblems.DownloadsOff();
        if (
            downloads
            && StartsTheFile(context.Request)
            && !await guests.TryCountDownloadAsync(id, context.RequestAborted)
        )
        {
            return SharedProblems.DownloadLimit();
        }

        using var place = await gates.EnterAsync(
            $"media:{id}",
            SharedLimits.MediaPerShare,
            SharedLimits.MediaWait,
            context.RequestAborted
        );
        if (place is null)
            return SharedProblems.Busy();
        var served = LibraryEndpoints.ServeFile(context, file.FullPath, download);
        Private(context);
        await served.ExecuteAsync(context);
        return TypedResults.Empty;
    }

    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> ThumbnailAsync(
        [AsParameters] SharedServices services,
        long id,
        string? path = null
    )
    {
        var (gate, _, gates, _, context) = services;
        if (await gate.PassedAsync(context, id) is not { } scope || scope.Resolve(path) is not { IsFolder: false } file)
            return SharedProblems.Gone();

        using var place = await gates.EnterAsync(
            $"media:{id}",
            SharedLimits.MediaPerShare,
            SharedLimits.MediaWait,
            context.RequestAborted
        );
        if (place is null)
            return SharedProblems.Busy();
        var thumbnails = scope.Library.GetRequiredService<ThumbnailService>();
        if (await thumbnails.GetAsync(file.Relative, context.RequestAborted) is not { } thumbnail)
            return SharedProblems.Gone();
        Private(context);
        await TypedResults
            .PhysicalFile(thumbnail, "image/jpeg", lastModified: File.GetLastWriteTimeUtc(thumbnail))
            .ExecuteAsync(context);
        return TypedResults.Empty;
    }

    /// <summary>
    /// A request for the file from its start: a whole download, or the first range of one. The next ranges of the same
    /// download (a player seeking, a download resumed) don't count again.
    /// </summary>
    private static bool StartsTheFile(HttpRequest request)
    {
        var range = request.Headers.Range.ToString();
        if (range.Length == 0)
            return true;
        return RangeHeaderValue.TryParse(range, out var parsed)
            && parsed.Ranges.FirstOrDefault() is { From: 0 or null } first
            && (first.From is not null || first.To is null);
    }

    /// <summary>Files of shares are kept by the guest's browser only, never by a shared cache (proxies).</summary>
    private static void Private(HttpContext context)
    {
        var headers = context.Response.Headers;
        // Pictures say no-store already (ServeFile): stricter, kept.
        if (!headers.ContainsKey(HeaderNames.CacheControl))
            headers.CacheControl = "private";
    }
}
