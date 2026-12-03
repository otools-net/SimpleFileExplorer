using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>An archive searched by name: its limits, cursors and the search through its catalog.</summary>
public static partial class ExploreEndpoints
{
    /// <summary>The shortest text searched.</summary>
    public const int MinSearchLength = 2;

    /// <summary>Matches on a page.</summary>
    public const int SearchPageSize = 100;

    /// <summary>How long a page searches at most before it answers with what it found.</summary>
    public const int SearchBudgetMilliseconds = 1000;

    private static readonly TimeSpan SearchBudget = TimeSpan.FromMilliseconds(SearchBudgetMilliseconds);

    private static async Task<
        Results<Ok<ArchiveSearch>, Accepted<ArchiveReading>, NotFound, ForbidHttpResult, ProblemHttpResult>
    > Search([AsParameters] ExploreServices services, [AsParameters] ArchiveSearchQuery query)
    {
        var (path, q, folder, after, limit, unlock) = query;
        var text = q?.Trim() ?? "";
        if (text.Length < MinSearchLength || text.Length > 256)
        {
            return TypedResults.Problem(
                $"Search with {MinSearchLength} to 256 characters.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        if (!TryParseSearchCursors(after, folder, out var cursor, out var inFolder))
        {
            return TypedResults.Problem(
                "`after` is not a cursor of this search.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var opened = await OpenCatalogAsync(services, path, unlock);
        if (opened.Refused is { } refused)
            return Refused<ArchiveSearch>(refused);
        var catalog = opened.Catalog!;
        var size = Math.Clamp(limit ?? SearchPageSize, 1, MaxPageSize);
        if (folder is not { } id)
            return TypedResults.Ok(SearchAll(catalog, text, cursor, size, services.Media));
        if (catalog.Folder(id) is null)
            return TypedResults.NotFound();
        var here = catalog.FindIn(id, text, inFolder, new PageBounds(size, SearchBudget));
        return TypedResults.Ok(
            new ArchiveSearch(
                [.. here.Folders.Select(ToItem), .. here.Files.Select(file => ToItem(file, services.Media))],
                here.Next is { } more ? Cursor(more) : null
            )
        );
    }

    /// <summary>
    /// Reads <paramref name="after"/>: a search's cursor for the whole archive, a listing's within a
    /// <paramref name="folder"/>; false when it is given and isn't one.
    /// </summary>
    private static bool TryParseSearchCursors(
        string? after,
        long? folder,
        out ArchiveSearchCursor? cursor,
        out ArchiveCursor? inFolder
    )
    {
        cursor = null;
        inFolder = null;
        if (after is null)
            return true;
        if (folder is null)
            return (cursor = ParseSearchCursor(after)) is not null;
        return (inFolder = ParseCursor(after)) is not null;
    }

    /// <summary>A page of the search through the whole archive, each item with the folder it is in.</summary>
    private static ArchiveSearch SearchAll(
        ArchiveCatalog catalog,
        string text,
        ArchiveSearchCursor? cursor,
        int size,
        MediaClassifier media
    )
    {
        var page = catalog.Search(text, cursor, size, SearchBudget);
        var items = page
            .Folders.Select(found => ToItem(found.Folder) with { Where = found.Where, In = found.Folder.ParentId })
            .Concat(
                page.Files.Select(found =>
                    ToItem(found.File, media) with
                    {
                        Where = found.Where,
                        In = found.File.FolderId,
                    }
                )
            )
            .ToList();
        return new ArchiveSearch(items, page.Next is { } next ? $"{(next.InFiles ? 'f' : 'd')}{next.Id}" : null);
    }

    internal static ArchiveSearchCursor? ParseSearchCursor(string token) =>
        token.Length is >= 2 and <= 24
        && token[0] is 'd' or 'f'
        && long.TryParse(token.AsSpan(1), System.Globalization.NumberStyles.None, null, out var id)
            ? new ArchiveSearchCursor(token[0] == 'f', id)
            : null;
}
