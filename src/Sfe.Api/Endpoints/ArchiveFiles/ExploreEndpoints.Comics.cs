using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Pictures.Comics;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>
/// Comic books read in the viewer (agents/docs/features/comic-reader.md): the pages of an archive (its pictures, in
/// reading order) from its catalog, then each page as a picture. Reading a comic is viewing it, as a book's pages
/// are: <c>files.view</c> at the archive is enough, and only pictures are served this way, never as a download.
/// </summary>
public static partial class ExploreEndpoints
{
    /// <summary>Pages listed at most: a comic has a few hundred.</summary>
    public const int MaxComicPages = 10_000;

    /// <summary>Files of the archive's list looked through at most for its pages.</summary>
    public const int MaxComicScanned = 100_000;

    private static readonly string ComicPagesDescription = $"""
        The pictures of the archive (JPEG, PNG, GIF, WebP, AVIF, BMP), in reading order: their paths compared
        folder by folder, numbers by their value ("page 2" before "page 10"). At most {MaxComicPages} pages,
        found among the first {MaxComicScanned} files of the list (`complete` false past either). Encrypted
        pictures are left out and counted (`encrypted`). The first question reads the archive's list, as
        `GET explore` does: 202 while it is read (ask again), the same limits and refusals.
        """;

    private const string ComicPageDescription = """
        `archive` is the archive's path, UTF-8 in base64url; `id` the page's id from `comic/pages`; `name` its
        name. Only pictures; always shown, never downloaded (`files.view` is enough). Larger than
        `Files:Archives:MaxPreviewMegabytes`: 413. The same checks as `GET explore/entry`.
        """;

    /// <summary>Maps the comic routes (<c>/files/comic</c>…).</summary>
    private static void MapComics(RouteGroupBuilder api)
    {
        var comic = api.MapGroup("/files/comic").WithTags("Files");
        comic
            .MapGet("/pages", ComicPagesAsync)
            .RequireRight(Rights.ViewFiles)
            .RequireRateLimiting(RequestLimits.Media)
            .FolderScoped("files.view at the archive")
            .WithName("GetComicPages")
            .WithSummary("The pages of a comic book (an archive of pictures), in reading order.")
            .WithDescription(ComicPagesDescription);
        comic
            .MapGet("/page/{archive}/{id:long}/{name}", GetComicPageAsync)
            .RequireRight(Rights.ViewFiles)
            .RequireRateLimiting(RequestLimits.Media)
            .NeverRunByPages()
            .FolderScoped("files.view at the archive")
            .WithName("GetComicPage")
            .WithSummary("One page of a comic book: a picture inside the archive, shown as it is read.")
            .WithDescription(ComicPageDescription);
    }

    private static async Task<
        Results<Ok<ComicPages>, Accepted<ArchiveReading>, NotFound, ForbidHttpResult, ProblemHttpResult>
    > ComicPagesAsync([AsParameters] ExploreServices services, string? path)
    {
        var opened = await OpenCatalogAsync(services, path, null);
        if (opened.Refused is { } refused)
            return Refused<ComicPages>(refused);
        var catalog = opened.Catalog!;
        var summary = catalog.Summary();
        var (files, whole) = catalog.FilesNamed(ComicFormats.IsPage, MaxComicPages, MaxComicScanned);
        var pages = files
            .Where(found => !found.File.Entry.Encrypted)
            .OrderBy(found => found.Path, ComicPageOrder.Instance)
            .Select(found => new ComicPage(found.File.Id, found.File.Name, found.Path, found.File.Entry.Size))
            .ToList();
        return TypedResults.Ok(
            new ComicPages(pages, summary.Complete && whole, summary.NeedsPassword, files.Count - pages.Count)
        );
    }

    private static async Task<
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>
    > GetComicPageAsync([AsParameters] ExploreServices services, string archive, long id, string name)
    {
        if (!ComicFormats.IsPage(name))
            return TypedResults.NotFound();
        var opened = await OpenEntryAsync(
            services,
            new EntryOpening(
                EpubEntries.PathOf(archive),
                new EntryKey(id, name, null),
                services.Options.CurrentValue.Files.Archives.MaxPreviewMegabytes * 1024L * 1024,
                null,
                Stored: true,
                Rights: [Rights.ViewFiles]
            )
        );
        return Serve(services.Context, opened, download: false);
    }
}
