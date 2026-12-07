using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A share's files, previews and zips (routes of <see cref="SharedEndpoints"/>).</summary>
public static partial class SharedEndpoints
{
    private const string RawDescription = """
        Range requests are supported (seeking in media). Every file is sandboxed, and a type a browser could run is
        always sent as an attachment (the guest page still reads documents such as PDF or Markdown to show them).
        Reading a file to show it works whatever the share's options, and never counts as a download.
        `download=true` asks the browser to save it: it needs a share that allows downloads (403 `downloads-off`),
        and counts towards its download limit (410 `download-limit` once reached; viewing goes on).
        """;

    private const string ZipDescription = """
        The whole share without `path`, else a folder or file of it, written while it is sent. Needs a share that
        allows downloads, and counts one download. The whole of a collection leaves out the files that can't be
        downloaded. An address downloads 2 zips at once, a share 4 (429).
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
        MapEpub(shared);
    }

    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> RawAsync(
        [AsParameters] SharedServices services,
        long id,
        string? path = null,
        bool download = false
    )
    {
        var (gate, guests, gates, _, context) = services;
        if (await gate.PassedAsync(context, id) is not { } scope)
            return SharedProblems.Gone();
        if (await scope.ResolveAsync(path, context.RequestAborted) is not { IsFolder: false } file)
            return SharedProblems.Gone();

        // Only an explicit download needs the option and counts: reading a document to show it is viewing.
        var downloads = download;
        if (downloads && !scope.MayDownload(file))
            return SharedProblems.DownloadsOff();
        using var place = await gates.EnterAsync(
            $"media:{id}",
            SharedLimits.MediaPerShare,
            SharedLimits.MediaWait,
            context.RequestAborted
        );
        if (place is null)
            return SharedProblems.Busy();
        if (downloads && !await CountedAsync(guests, scope, file, context))
            return SharedProblems.DownloadLimit();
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
        if (await gate.PassedAsync(context, id) is not { } scope)
            return SharedProblems.Gone();
        if (await scope.ResolveAsync(path, context.RequestAborted) is not { IsFolder: false } file)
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
    /// Whether a download may go on: one that sends the file's first byte counts towards the share's limit (refused
    /// once it is reached); the next parts of the same download (a download resumed) don't count again, but are
    /// refused too once the limit is reached.
    /// </summary>
    private static async Task<bool> CountedAsync(
        PublicShareGuests guests,
        SharedScope scope,
        SharedPlace file,
        HttpContext context
    ) =>
        SendsTheStart(context.Request, new FileInfo(file.FullPath).Length)
            ? await guests.TryCountDownloadAsync(scope.Share.Id, context.RequestAborted)
            : !scope.Share.LimitReached;

    /// <summary>
    /// The answer holds the file's first byte: no range, a range from byte 0, a suffix as long as the file, or
    /// several ranges (served as the whole file). Only one range starting later is the rest of a download.
    /// </summary>
    internal static bool SendsTheStart(HttpRequest request, long length)
    {
        var range = request.Headers.Range.ToString();
        if (range.Length == 0 || !RangeHeaderValue.TryParse(range, out var parsed) || parsed.Ranges.Count != 1)
            return true;
        var only = parsed.Ranges.First();
        return only.From is 0 || (only.From is null && only.To >= length);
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
