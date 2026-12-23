using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>Browsing the library and serving its files, thumbnails and links.</summary>
public static class LibraryEndpoints
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = CreateContentTypes();

    /// <summary>Images (thumbnails and pictures) are not cached by the browser.</summary>
    private const string NoStore = "no-store";

    /// <summary>Maps the library routes: browsing, files, thumbnails.</summary>
    public static RouteGroupBuilder MapLibraryEndpoints(this RouteGroupBuilder api)
    {
        BrowseEndpoints.MapBrowse(api);
        SearchAidEndpoints.MapSearchAids(api);
        FolderTreeEndpoints.MapFolderTree(api);
        TimelineEndpoints.MapTimeline(api);

        FileLinkEndpoints.MapFileLinks(api);

        api.MapGet("/thumbnails/{**path}", ThumbnailAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the file")
            .WithName("GetThumbnail")
            .WithTags("Library")
            .WithSummary("JPEG preview of a video, an image or an office document.");

        api.MapGet("/pictures/{**path}", ShownPictureAsync)
            .RequireRateLimiting(RequestLimits.Media)
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the file")
            .WithName("GetShownPicture")
            .WithTags("Library")
            .WithSummary("A HEIC or camera RAW picture as a JPEG browsers show.")
            .WithDescription(
                "HEIC pictures decoded by ffmpeg (at most 4096 pixels a side), RAW files through the JPEG preview their"
                    + " camera stored, turned upright. 404 for other files, and when the file holds no picture SFE can"
                    + " show (or ffmpeg is missing for a HEIC file)."
            );

        return api;
    }

    /// <summary>
    /// The problem type of a browse whose library folder doesn't exist (moved drive, folder renamed, new install).
    /// </summary>
    public const string LibraryRootMissingType = ProblemTypes.LibraryRootMissing;

    /// <summary>
    /// A file of the library, with range requests (seeking in media) and the right type for players. Its content is
    /// anyone's who can write in the library: it is sandboxed (<see cref="SecurityHeaders.FilePolicy"/>), and a type
    /// the browser could run as a page (HTML, SVG, XML...) is only ever downloaded (<see cref="OpensInline"/>). A
    /// script or a style sheet is served as a plain download type, so no page of the app can load it as its own.
    /// </summary>
    internal static PhysicalFileHttpResult ServeFile(HttpContext context, string fullPath, bool download)
    {
        var contentType = ContentTypeOf(fullPath);

        // Pictures are not kept by the browser: an edited or replaced photo shows up as it is now.
        if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            context.Response.Headers[HeaderNames.CacheControl] = NoStore;
        context.Response.Headers[HeaderNames.ContentSecurityPolicy] = SecurityHeaders.FilePolicy;

        return TypedResults.PhysicalFile(
            fullPath,
            contentType,
            fileDownloadName: download || !OpensInline(contentType) ? Path.GetFileName(fullPath) : null,
            lastModified: File.GetLastWriteTimeUtc(fullPath),
            enableRangeProcessing: true
        );
    }

    private static async Task<Results<PhysicalFileHttpResult, NotFound>> ThumbnailAsync(
        ThumbnailService thumbnails,
        [AsParameters] LibraryRequest library,
        string path,
        CancellationToken cancellationToken
    )
    {
        var (browser, paths, current, _, _, _, context) = library;
        if ((await current.GetAsync()).Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return TypedResults.NotFound();
        var thumbnail = await thumbnails.GetAsync(path, cancellationToken);
        if (thumbnail is null)
            return TypedResults.NotFound();

        // The disk cache is the only thumbnail cache: the browser asks again, so a regenerated thumbnail shows at once.
        context.Response.Headers[HeaderNames.CacheControl] = NoStore;
        return TypedResults.PhysicalFile(thumbnail, "image/jpeg", lastModified: File.GetLastWriteTimeUtc(thumbnail));
    }

    private static async Task<Results<PhysicalFileHttpResult, NotFound>> ShownPictureAsync(
        ShownPictures pictures,
        [AsParameters] LibraryRequest library,
        string path,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, _, _, context) = library;
        if ((await current.GetAsync()).Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return TypedResults.NotFound();
        if (
            !paths.TryResolve(path, out var source)
            || await pictures.GetAsync(source, cancellationToken) is not { } jpeg
        )
        {
            return TypedResults.NotFound();
        }

        // As thumbnails: the cache is on disk, an edited file shows its new picture at once.
        context.Response.Headers[HeaderNames.CacheControl] = NoStore;
        return TypedResults.PhysicalFile(jpeg, "image/jpeg", lastModified: File.GetLastWriteTimeUtc(jpeg));
    }

    /// <summary>
    /// The type a file of this name is served as (the players' mappings: <c>.mkv</c> as WebM…); never one a page could
    /// run or apply (<see cref="LibraryContent.SafeType"/>).
    /// </summary>
    internal static string ContentTypeOf(string name)
    {
        if (!ContentTypes.TryGetContentType(name, out var contentType))
            return "application/octet-stream";
        return LibraryContent.SafeType(contentType);
    }

    /// <summary>
    /// Pictures, videos, audio and plain text open in the browser; anything else is downloaded. SVG pictures are
    /// documents that run scripts when opened by themselves: they still show in &lt;img&gt;, which ignores the
    /// download.
    /// </summary>
    internal static bool OpensInline(string contentType) =>
        contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
        || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase)
        || (
            contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            && !contentType.Contains("svg", StringComparison.OrdinalIgnoreCase)
        );

    private static FileExtensionContentTypeProvider CreateContentTypes()
    {
        var provider = new FileExtensionContentTypeProvider();
        // Labelling Matroska as WebM lets browsers try to play it.
        provider.Mappings[".mkv"] = "video/webm";
        provider.Mappings[".webm"] = "video/webm";
        provider.Mappings[".ts"] = "video/mp2t";
        provider.Mappings[".flv"] = "video/x-flv";
        provider.Mappings[".m4v"] = "video/mp4";
        provider.Mappings[".avif"] = "image/avif";
        provider.Mappings[".opus"] = "audio/ogg";
        provider.Mappings[".flac"] = "audio/flac";
        return provider;
    }
}
