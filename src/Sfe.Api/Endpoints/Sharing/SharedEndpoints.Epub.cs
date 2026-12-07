using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A shared EPUB book's files, for the guest page's reader (route of <see cref="SharedEndpoints"/>).</summary>
public static partial class SharedEndpoints
{
    /// <summary>The <c>book</c> segment naming the share's own file (a share of one book: its path is empty).</summary>
    internal const string ShareOwnBook = "-";

    private static readonly string EpubDescription = $"""
        As `files/epub` for a book of the share. `book` is the book's `path` in the share (as `raw` takes it), UTF-8
        in base64url, or `{ShareOwnBook}` for the book of a share of one file. `entry` is the file's name in the
        book's zip (any case when it isn't found as written); 404 for one that isn't there, a folder, or one larger
        than {EpubEntries.MaxEntryBytes / (1024 * 1024)} MB. Sandboxed as the share's files are; reading a book
        never counts as a download.
        """;

    private static void MapEpub(RouteGroupBuilder shared) =>
        shared
            .MapGet("/{id:long}/epub/{book}/{**entry}", EpubEntryAsync)
            .RequireRateLimiting(SharedLimits.Media)
            .NeverRunByPagesButStyled()
            .WithName("GetPublicShareEpubEntry")
            .WithSummary("A file inside an EPUB book of the share (a chapter, a style, a picture, a font).")
            .WithDescription(EpubDescription);

    private static async Task<Results<FileStreamHttpResult, ProblemHttpResult>> EpubEntryAsync(
        [AsParameters] SharedServices services,
        long id,
        string book,
        string? entry
    )
    {
        var (gate, _, gates, _, context) = services;
        var path = book == ShareOwnBook ? string.Empty : EpubEntries.PathOf(book);
        if (
            path is null
            || await gate.PassedAsync(context, id) is not { } scope
            || await scope.ResolveAsync(path, context.RequestAborted) is not { IsFolder: false } file
            || !file.FullPath.EndsWith(".epub", StringComparison.OrdinalIgnoreCase)
        )
        {
            return SharedProblems.Gone();
        }

        using var place = await gates.EnterAsync(
            $"media:{id}",
            SharedLimits.MediaPerShare,
            SharedLimits.MediaWait,
            context.RequestAborted
        );
        if (place is null)
            return SharedProblems.Busy();
        try
        {
            return await EpubEndpoints.ServeEntryAsync(context, file.FullPath, entry) is { } served
                ? served
                : SharedProblems.Gone();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return EpubEndpoints.CantRead();
        }
    }
}
