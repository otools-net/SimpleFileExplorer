using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>
/// Archives explored without being unpacked (agents/docs/features/archive-reading.md): a folder of the archive at a
/// time, in pages, from its catalog; one entry's data, for the viewer or to download. The archive's content is the
/// file's content: listing needs <c>files.view</c> at it, opening an entry also <c>files.download</c>.
/// </summary>
public static partial class ExploreEndpoints
{
    /// <summary>The problem type of a file that isn't an archive SFE reads.</summary>
    public const string NotExplorableType = ProblemTypes.NotExplorable;

    /// <summary>The problem type of an archive that can't be read (broken, split, unknown method).</summary>
    public const string UnreadableType = ProblemTypes.ArchiveUnreadable;

    /// <summary>The problem type of an entry past a limit.</summary>
    public const string TooLargeType = ProblemTypes.TooLarge;

    /// <summary>The problem type of a password that doesn't open the archive.</summary>
    public const string WrongPasswordType = ProblemTypes.WrongPassword;

    /// <summary>The problem type of a password given for an archive that needs none.</summary>
    public const string NotProtectedType = ProblemTypes.NotProtected;

    /// <summary>The header carrying an archive's unlock.</summary>
    public const string UnlockHeader = "X-SFE-Archive-Unlock";

    /// <summary>
    /// The most of an entry read to try a password: its checks are at its start (zip) or come with its data.
    /// </summary>
    private const int TryBytes = 16 * 1024 * 1024;

    /// <summary>Items on a page when the request names no limit.</summary>
    public const int PageSize = 200;

    /// <summary>Folders deep at most for a listing to give its path (one lookup per level).</summary>
    public const int MaxPathDepth = 64;

    /// <summary>Items on a page at most.</summary>
    public const int MaxPageSize = 1000;

    /// <summary>The problem type of an archive whose list is still being read: ask again.</summary>
    public const string ReadingType = ProblemTypes.ArchiveReading;

    /// <summary>Folders and files of an archive chosen at most for one extraction.</summary>
    public const int MaxExtractChosen = 10_000;

    private static readonly string ExploreArchiveDescription = $"""
        `folder` is a folder's id (from a previous answer; the root without it) or `at` its path inside the
        archive. The first question about an archive reads its list once, in the background: 202 with the
        entries read so far until it is ready (ask again). `after` is the previous page's `next`; `limit` at
        most {MaxPageSize} (default {PageSize}). An archive not read yet starts its read,
        {CatalogBuildLimits.PerMinute} a minute per caller at most (429 past it). 409 (`{NotExplorableType}`)
        for a file that isn't an archive SFE explores (one file compressed alone, a compressed tar over
        `Files:Archives:MaxCompressedTarMegabytes`, a name its bytes deny); 422 (`{UnreadableType}`) when it
        can't be read now. `complete` false: the list stopped (`stopped` says why).
        """;

    private static readonly string SearchArchiveDescription = $"""
        `q` (at least {MinSearchLength} characters) is looked for in the names of the whole archive, the catalog
        looked through for {SearchBudgetMilliseconds} ms at most per request: a page may hold fewer than `limit`
        (default {SearchPageSize}, at most {MaxPageSize}) and still have a `next` (ask again with `after`). Each
        item has `where`, the path of its folder. With `folder` (a folder's id), only what is right inside that
        folder, in its order (folders first, by name), without `where`. 202 while the list is read, as for
        `GET explore`.
        """;

    private static readonly string GetArchiveEntryDescription = $"""
        `archive` is the archive's path, UTF-8 in base64url; `id` the entry's id in its listing; `name` its name
        (the browser's file name). Sandboxed as the library's files are, inline only for what the browser shows
        safely (pictures, audio, video, plain text), downloaded otherwise or with `download=true`. Larger than
        `Files:Archives:MaxPreviewMegabytes` only with `download=true` (413 `{TooLargeType}` otherwise). An
        entry claiming more than `Files:Archives:MaxCompressionRatio` times its packed size is refused (422);
        one that would unpack more than `Files:Archives:MaxSkippedMegabytes` of the files before it (a solid 7z
        or rar, a compressed tar) too (413 `{TooLargeType}`: extract it). Its data is held to the size the
        archive declares: more or less is a broken archive, and the download is cut off. `unlock` (from
        `unlock`) opens an encrypted entry, or any of an archive whose list is encrypted.
        """;

    private const string GetArchiveEntryAtDescription = """
        `at` is the file's path inside the archive (folders separated by `/`; as written, else in any case): the
        address the links and pictures of a document of the archive lead to. The same rights, checks and answers
        as by id.
        """;

    private static readonly string GetArchiveEntryTextDescription = $"""
        `id` is the entry's id in the archive's listing (or `at` its path in the archive); `encoding` reads it
        in that encoding rather than the one it seems to have. Up to {TextEndpoints.MaxBytes / (1024 * 1024)} MB
        (413 `{TooLargeType}`: download it); 415 `{TextEndpoints.NotTextType}` when it isn't text. `access`
        allows nothing: an entry is never saved over. The same checks as `GET explore/entry` (password,
        compression ratio, files before it in a solid block).
        """;

    private static readonly string ExtractArchiveDescription = $"""
        Starts an extraction job and answers its first state (202), followed as moves and copies are
        (`GET api/files/jobs/:id`, `answer`, `cancel`). `newFolder` (default): into a new folder named after the
        archive (after its one top folder when it has one), never mixed with what is there; else straight into
        `target`, where name clashes are asked as `conflicts` says. `folders` and `files` (at most
        {MaxExtractChosen}, ids of the archive's listing: its list must have been read, else 409
        `{ReadingType}`) choose what is extracted, each from its own name. Names leading out of the folder,
        links, names the system refuses, and files claiming more than `Files:Archives:MaxCompressionRatio` times
        their packed size are left out and listed in the result. A protected archive needs `unlock` (or
        `password`): a wrong one fails the job before anything stays. Cancelled or failed, nothing half written
        stays. At most {RequestLimits.UnlocksPerMinute} a minute per caller.
        """;

    private static readonly string UnlockArchiveDescription = $"""
        Checked on the archive itself: its encrypted list (7z, rar), else its smallest encrypted file read
        through (its checks and authentication). 422 (`{WrongPasswordType}`) for a wrong one, 409
        (`{NotProtectedType}`) for an archive that has nothing encrypted, 202 while its list is still being
        read. At most {RequestLimits.UnlocksPerMinute} a minute per caller (429). The password stays in the
        server's memory only, behind the unlock: never logged, never answered; the unlock serves its caller
        only, for this archive as it is, until 15 minutes unused or a sign-out.
        """;

    /// <summary>Maps the explore routes (<c>/files/explore</c>…).</summary>
    public static RouteGroupBuilder MapExploreEndpoints(this RouteGroupBuilder api)
    {
        var explore = api.MapGroup("/files/explore").WithTags("Files");

        MapListing(explore);
        MapEntries(explore);
        MapComics(api);
        api.MapPost("/files/jobs/extract", Extract)
            .RequireRight(Rights.ExtractFiles)
            .RequireRateLimiting(RequestLimits.Unlock)
            .FolderScoped(
                "files.view and files.download at the archive, files.extract at the target (checked again as the job "
                    + "runs); replacing: the right to delete there"
            )
            .WithTags("Files")
            .WithName("ExtractArchive")
            .WithSummary(
                "Extracts an archive (zip, 7z, rar, tar, gz…), all of it or the entries chosen, in the background."
            )
            .WithDescription(ExtractArchiveDescription);
        explore
            .MapPost("/unlock", Unlock)
            .RequireRight(Rights.ViewFiles)
            .RequireRateLimiting(RequestLimits.Unlock)
            .FolderScoped("files.view at the archive")
            .WithName("UnlockArchive")
            .WithSummary("Tries a password on an archive; answers an unlock for the requests that need it.")
            .WithDescription(UnlockArchiveDescription);
        return api;
    }

    /// <summary>An archive listed and searched.</summary>
    private static void MapListing(RouteGroupBuilder explore)
    {
        explore
            .MapGet("", List)
            .RequireRight(Rights.ViewFiles)
            .RequireRateLimiting(RequestLimits.Media)
            .FolderScoped("files.view at the archive")
            .WithName("ExploreArchive")
            .WithSummary(
                "A folder of an archive (zip, 7z, rar, tar), in pages: its folders first, then its files, by name."
            )
            .WithDescription(ExploreArchiveDescription);
        explore
            .MapGet("/search", Search)
            .RequireRight(Rights.ViewFiles)
            .RequireRateLimiting(RequestLimits.Search)
            .FolderScoped("files.view at the archive")
            .WithName("SearchArchive")
            .WithSummary(
                "Folders and files of an archive, or of one of its folders, whose name holds a text (any case)."
            )
            .WithDescription(SearchArchiveDescription);
    }

    /// <summary>One entry of an archive: by id, by path, as text.</summary>
    private static void MapEntries(RouteGroupBuilder explore)
    {
        explore
            .MapGet("/entry/{archive}/{id:long}/{name}", GetEntryAsync)
            .RequireRight(Rights.Download)
            .RequireRateLimiting(RequestLimits.Media)
            .NeverRunByPages()
            .FolderScoped("files.view and files.download at the archive")
            .WithName("GetArchiveEntry")
            .WithSummary("One file inside an archive, decompressed as it is read: for the viewer, or downloaded.")
            .WithDescription(GetArchiveEntryDescription);
        explore
            .MapGet("/entry/{archive}/at/{**at}", GetEntryAtAsync)
            .RequireRight(Rights.Download)
            .RequireRateLimiting(RequestLimits.Media)
            .NeverRunByPages()
            .FolderScoped("files.view and files.download at the archive")
            .WithName("GetArchiveEntryAt")
            .WithSummary(
                "One file inside an archive by its path in the archive, as `entry/{archive}/{id}/{name}` serves it."
            )
            .WithDescription(GetArchiveEntryAtDescription);
        explore
            .MapGet("/text", GetTextAsync)
            .RequireRight(Rights.Download)
            .RequireRateLimiting(RequestLimits.Media)
            .FolderScoped("files.view and files.download at the archive")
            .WithName("GetArchiveEntryText")
            .WithSummary(
                "A text file inside an archive, decoded as `GET api/files/text` decodes a library file; read only."
            )
            .WithDescription(GetArchiveEntryTextDescription);
    }

    private static async Task<
        Results<Ok<ArchiveListing>, Accepted<ArchiveReading>, NotFound, ForbidHttpResult, ProblemHttpResult>
    > List([AsParameters] ExploreServices services, [AsParameters] ArchiveListQuery query)
    {
        var opened = await OpenCatalogAsync(services, query.Path, query.Unlock);
        if (opened.Refused is { } refused)
            return Refused<ArchiveListing>(refused);
        var catalog = opened.Catalog!;
        var id = query.At is null ? query.Folder ?? ArchiveCatalog.RootId : catalog.FindFolder(query.At);
        if (id is null || catalog.Folder(id.Value) is not { } shown)
            return TypedResults.NotFound();
        if (query.After is not null && ParseCursor(query.After) is null)
        {
            return TypedResults.Problem(
                "`after` is not a cursor of this listing.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        return TypedResults.Ok(ListingOf(opened, shown, query, services.Media));
    }

    /// <summary>The page of <paramref name="shown"/> that <paramref name="query"/> asks for.</summary>
    private static ArchiveListing ListingOf(
        OpenedCatalog opened,
        ArchiveFolder shown,
        ArchiveListQuery query,
        MediaClassifier media
    )
    {
        var (catalog, format, password) = (opened.Catalog!, opened.Format, opened.Password);
        var id = shown.Id;
        var summary = catalog.Summary();
        var page = catalog.Children(id, ParseCursor(query.After), Math.Clamp(query.Limit ?? PageSize, 1, MaxPageSize));
        var trail = catalog.Trail(id, 4)!;
        var items = page.Folders.Select(ToItem).Concat(page.Files.Select(file => ToItem(file, media))).ToList();
        var encryptedFiles = !catalog.InMemory && catalog.SmallestEncrypted() is not null;
        return new ArchiveListing(
            FormatName(format),
            summary.Complete,
            summary.Stopped,
            summary.NeedsPassword,
            summary.Entries,
            summary.LeftOut,
            ToItem(shown),
            new ArchiveTrail(trail.Skipped, [.. trail.Last.Select(crumb => new ArchiveCrumb(crumb.Id, crumb.Name))]),
            items,
            page.Next is { } next ? Cursor(next) : null,
            Protected: catalog.InMemory || encryptedFiles,
            Unlocked: password is not null,
            Path: query.After is null && shown.Depth <= MaxPathDepth ? catalog.PathOf(id) : null
        );
    }

    private static ArchiveItem ToItem(ArchiveFolder folder) =>
        new(
            "folder",
            folder.Id,
            folder.Name,
            folder.Size,
            folder.Packed,
            folder.Time,
            false,
            folder.Folders,
            folder.Files,
            folder.AllFiles
        );

    private static ArchiveItem ToItem(ArchiveFile file, MediaClassifier media) =>
        new(
            file.Entry.Kind switch
            {
                ArchiveEntryKind.File => "file",
                ArchiveEntryKind.Link => "link",
                _ => "other",
            },
            file.Id,
            file.Name,
            file.Entry.Size,
            file.Entry.Packed,
            file.Entry.Time,
            file.Entry.Encrypted,
            Media: file.Entry.Kind != ArchiveEntryKind.File
                ? null
                : media.Classify(Path.GetExtension(file.Name)) switch
                {
                    ItemKind.Image => "image",
                    ItemKind.Video => "video",
                    ItemKind.Audio => "audio",
                    _ => null,
                }
        );

    private static string FormatName(ArchiveFormat format) =>
        format switch
        {
            ArchiveFormat.Zip => "zip",
            ArchiveFormat.SevenZip => "7z",
            ArchiveFormat.Rar => "rar",
            ArchiveFormat.Tar => "tar",
            ArchiveFormat.TarGzip => "tar.gz",
            ArchiveFormat.TarBzip2 => "tar.bz2",
            ArchiveFormat.TarXz => "tar.xz",
            _ => "other",
        };

    private static ProblemHttpResult NotExplorable() =>
        TypedResults.Problem(
            "This file can't be explored: it isn't an archive SFE reads, or listing it would mean unpacking all of it "
                + "(extract it instead).",
            statusCode: StatusCodes.Status409Conflict,
            type: NotExplorableType
        );

    /// <summary>A page's end as an opaque token: <c>d</c>/<c>f</c> (folders, files), the id, the name.</summary>
    internal static string Cursor(ArchiveCursor cursor) =>
        Base64Url($"{(cursor.InFiles ? 'f' : 'd')}{cursor.Id}\n{cursor.Name}");

    internal static ArchiveCursor? ParseCursor(string? token)
    {
        if (
            string.IsNullOrEmpty(token)
            || token.Length > 8192
            || EpubEntries.PathOf(token) is not { Length: >= 2 } text
        )
        {
            return null;
        }

        var line = text.IndexOf('\n');
        if (line < 2 || text[0] is not ('d' or 'f') || !long.TryParse(text.AsSpan(1, line - 1), out var id))
            return null;
        return new ArchiveCursor(text[0] == 'f', text[(line + 1)..], id);
    }

    private static string Base64Url(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
