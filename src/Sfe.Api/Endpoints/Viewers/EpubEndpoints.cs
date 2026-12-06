using System.IO.Compression;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// The files inside an EPUB book, for the reader of the web client (agents/docs/features/epub-reader.md): served by
/// the app itself, so that the book's chapters, styles, pictures and fonts load under the app's own policy (nothing
/// of the book runs).
/// </summary>
public static class EpubEndpoints
{
    private static readonly string GetEpubEntryDescription = $"""
        `book` is the book's path, UTF-8 in base64url, so that the links inside the book (`../images/cover.jpg`)
        resolve under it. `entry` is the file's name in the book's zip (any case when it isn't found as
        written); 404 for one that isn't there, a folder, or one larger than
        {EpubEntries.MaxEntryBytes / (1024 * 1024)} MB. Read from the zip as asked, never unpacked; sandboxed as
        the library's files are.
        """;

    /// <summary>Maps the epub routes (<c>/files/epub/{book}/{**entry}</c>…).</summary>
    public static RouteGroupBuilder MapEpubEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/files/epub/{book}/{**entry}", GetEntryAsync)
            .RequireRight(Rights.ViewFiles)
            .NeverRunByPagesButStyled()
            .FolderScoped("files.view at the book")
            .WithName("GetEpubEntry")
            .WithTags("Files")
            .WithSummary("A file inside an EPUB book (a chapter, a style, a picture, a font), for the reader.")
            .WithDescription(GetEpubEntryDescription);
        return api;
    }

    private static async Task<
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>
    > GetEntryAsync([AsParameters] EpubServices services, HttpContext context, string book, string? entry)
    {
        var (paths, serverFiles, work, current) = services;
        var state = await current.GetAsync();
        if (
            EpubEntries.PathOf(book) is not { } path
            || !paths.TryResolve(path, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
            || !full.EndsWith(".epub", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(full)
            || FileEndpoints.Protected(full, serverFiles, work)
        )
        {
            return TypedResults.NotFound();
        }

        if (state.Check(paths, canonical, Rights.ViewFiles) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.NotFound ? TypedResults.NotFound() : TypedResults.Forbid();

        try
        {
            return await ServeEntryAsync(context, full, entry) is { } served ? served : TypedResults.NotFound();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return CantRead();
        }
    }

    /// <summary>500: the book is there but can't be read now.</summary>
    internal static ProblemHttpResult CantRead() =>
        TypedResults.Problem(
            "The book can't be read now (in use, or the server may not read it).",
            statusCode: StatusCodes.Status500InternalServerError
        );

    /// <summary>
    /// The file <paramref name="entry"/> of the book at <paramref name="full"/> (checked by the caller), sandboxed as
    /// the library's files are; null when the book isn't a zip or has no such file. Throws
    /// <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when the book can't be read.
    /// </summary>
    internal static async Task<FileStreamHttpResult?> ServeEntryAsync(HttpContext context, string full, string? entry)
    {
        ZipArchive archive;
        try
        {
            archive = await OpenBookAsync(full);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        if (EpubEntries.Find(archive, entry ?? string.Empty) is not { } found)
        {
            archive.Dispose();
            return null;
        }
        context.Response.RegisterForDispose(archive);

        var info = new FileInfo(full);
        context.Response.Headers[HeaderNames.ContentSecurityPolicy] = SecurityHeaders.FilePolicy;
        // Asked again each time (a book replaced shows as it is now), answered 304 while the book is the same.
        context.Response.Headers[HeaderNames.CacheControl] = "private, no-cache";
        return TypedResults.Stream(
            found.Open(),
            EpubEntries.ContentTypeOf(found.FullName),
            lastModified: info.LastWriteTimeUtc,
            entityTag: new EntityTagHeaderValue($"\"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}\"")
        );
    }

    /// <summary>The book's zip, read from a stream that is closed again when it isn't one.</summary>
    private static async Task<ZipArchive> OpenBookAsync(string full)
    {
        var stream = new FileStream(
            full,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            64 * 1024,
            useAsync: true
        );
        try
        {
            return new ZipArchive(stream, ZipArchiveMode.Read);
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }
}
