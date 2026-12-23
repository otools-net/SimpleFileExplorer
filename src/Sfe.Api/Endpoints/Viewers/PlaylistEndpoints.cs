using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Playlists;
using Otools.Net.Sfe.Core.Files.TextFiles;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// M3U and M3U8 playlists of the library, read for the music player (agents/docs/features/playlists.md): each entry
/// with the file it points to, when the caller may open it. Saving a playlist is an upload (the client writes the
/// file), so no route writes them.
/// </summary>
public static class PlaylistEndpoints
{
    /// <summary>The largest playlist read.</summary>
    public const long MaxBytes = 2 * 1024 * 1024;

    /// <summary>The most entries answered: a longer playlist is cut (<c>truncated</c>).</summary>
    public const int MaxEntries = 5000;

    /// <summary>Items given to the index at once (its queries name each path).</summary>
    private const int IndexBatch = 500;

    private static readonly string GetPlaylistDescription = $"""
        Only `.m3u` and `.m3u8` files (400 otherwise), of at most {MaxBytes / (1024 * 1024)} MB (413), read as
        UTF-8 when they are valid UTF-8 and as windows-1252 otherwise. Relative paths are read from the playlist's
        folder, with `/` or `\` between their parts; an absolute path or a `file:` URI counts when it is inside the
        library's folder on this server. Web addresses are never followed (`web`). An entry that points to nothing
        the caller may open with `files.view` is `missing`, whatever the reason. At most {MaxEntries} entries.
        """;

    /// <summary>Maps <c>GET /files/playlist</c>.</summary>
    public static RouteGroupBuilder MapPlaylistEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/files/playlist", GetAsync)
            .WithTags("Files")
            .RequireRight(Rights.ViewFiles)
            .FolderScoped("files.view at the playlist and at each entry")
            .WithName("GetPlaylist")
            .WithSummary("The entries of a playlist file, each with the file of the library it points to.")
            .WithDescription(GetPlaylistDescription);
        return api;
    }

    private static async Task<Results<Ok<PlaylistView>, NotFound, ForbidHttpResult, ProblemHttpResult>> GetAsync(
        [AsParameters] PlaylistServices services,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (full, canonical, state, refused) = await TextEndpoints.ResolveAsync(
            services.Paths,
            services.ServerFiles,
            services.Work,
            services.Current,
            path
        );
        if (refused is { } forbidden)
            return forbidden ? TypedResults.Forbid() : TypedResults.NotFound();
        if (!IsPlaylist(canonical))
            return TypedResults.Problem("It is not a playlist (.m3u or .m3u8).", statusCode: 400);

        FileRead? read;
        try
        {
            read = await services.Content.ReadAsync(full, MaxBytes, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Never the server's message: it names the full path.
            return TypedResults.Problem("The playlist can't be read now.", statusCode: 500);
        }
        if (read is null)
            return TypedResults.NotFound();
        if (read.Bytes is not { } bytes)
        {
            return TypedResults.Problem(
                "The playlist is too large.",
                statusCode: 413,
                type: TextEndpoints.TooLargeType
            );
        }

        var text = TextCodec.Decode(bytes)?.Text ?? string.Empty;
        var lines = PlaylistParser.Parse(text, MaxEntries, out var truncated);
        var entries = new PlaylistEntryReader(services, state).Read(lines, ParentOf(canonical));
        return TypedResults.Ok(
            new PlaylistView(canonical, await WithIndexDataAsync(services, entries, cancellationToken), truncated)
        );
    }

    /// <summary>A file named <c>.m3u</c> or <c>.m3u8</c>.</summary>
    public static bool IsPlaylist(string path) =>
        path.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);

    private static string ParentOf(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? string.Empty : path[..slash];
    }

    /// <summary>
    /// The found entries' items with what the index knows (music tags, duration), a batch at a time; as the disk shows
    /// them when the index can't be read (logged).
    /// </summary>
    private static async Task<IReadOnlyList<PlaylistEntry>> WithIndexDataAsync(
        PlaylistServices services,
        List<PlaylistEntry> entries,
        CancellationToken cancellationToken
    )
    {
        var found = entries.Select((entry, i) => (entry.Item, i)).Where(e => e.Item is not null).ToList();
        try
        {
            foreach (var batch in found.Chunk(IndexBatch))
            {
                var items = await services.Tags.AttachIndexDataAsync(
                    [.. batch.Select(e => e.Item!)],
                    cancellationToken
                );
                for (var i = 0; i < batch.Length; i++)
                    entries[batch[i].i] = entries[batch[i].i] with { Item = items[i] };
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            services.Logger.LogWarning(ex, "Cannot read what the index knows of a playlist's files");
        }
        return entries;
    }
}
