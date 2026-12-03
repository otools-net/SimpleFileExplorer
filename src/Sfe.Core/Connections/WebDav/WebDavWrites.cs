using System.Net;
using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// Changes on a WebDAV server, paths from the connection's address: new folders (<c>MKCOL</c>), moves and renames
/// (<c>MOVE</c>), copies (<c>COPY</c>, a folder with everything in it), deletes (<c>DELETE</c>: for good, a WebDAV
/// server has no trash). A name taken is checked before writing (<see cref="PlaceAsync"/>), and the request still
/// says not to overwrite (<c>Overwrite: F</c>) unless a file replaces a file.
/// </summary>
internal sealed class WebDavWrites(WebDavApi api, WebDavStorage storage)
{
    private static readonly HttpMethod MakeCollection = new("MKCOL");
    private static readonly HttpMethod Move = new("MOVE");
    private static readonly HttpMethod Copy = new("COPY");

    /// <summary>
    /// A new folder; <see cref="RemoteErrorKind.Exists"/> when something is there, asked first: some servers answer
    /// a <c>MKCOL</c> of a folder already there with <c>201</c> (rclone's).
    /// </summary>
    public async Task<WebDavEntry> CreateFolderAsync(string full, CancellationToken cancellationToken)
    {
        var taken = await storage.EntryAsync(full, cancellationToken) is not null;
        if (taken || !await MakeFolderAsync(full, cancellationToken))
        {
            var name = RemotePaths.NameOf(full);
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{name}” is already there.");
        }
        return await storage.EntryAsync(full, cancellationToken) ?? new WebDavEntry(full, true, null, null);
    }

    /// <summary>
    /// The folder at <paramref name="full"/>, made with those missing above it (an upload's folders).
    /// </summary>
    public async Task EnsureFolderAsync(string full, CancellationToken cancellationToken)
    {
        if (full.Length == 0)
            return;
        if (await storage.EntryAsync(full, cancellationToken) is { } entry)
        {
            if (entry.IsFolder)
                return;
            {
                var name = RemotePaths.NameOf(full);
                throw new RemoteStorageException(RemoteErrorKind.Exists, $"A file is named “{name}”.");
            }
        }
        await EnsureFolderAsync(RemotePaths.Parent(full), cancellationToken);
        // Made meanwhile by another upload of the same folder: there it is.
        await MakeFolderAsync(full, cancellationToken);
    }

    /// <summary>Moves or copies an item; <paramref name="from"/> and <paramref name="to"/> from the address.</summary>
    public async Task<WebDavEntry> RelocateAsync(
        string from,
        string to,
        RemoteConflict conflict,
        bool move,
        CancellationToken cancellationToken
    )
    {
        var source = await storage.EntryAsync(from, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item on the WebDAV server.");
        if (source.IsFolder && RemotePaths.IsInTree(to, from, StringComparison.Ordinal) && to != from)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "A folder cannot go into itself.");
        if (move && to == from)
            return source;

        // A rename changing the case only meets itself on a server ignoring case: not a clash.
        var (target, overwrite) =
            move && to.Equals(from, StringComparison.OrdinalIgnoreCase)
                ? (to, false)
                : await PlaceAsync(to, conflict, source.IsFolder, cancellationToken);
        using var response = await api.SendAsync(
            move ? Move : Copy,
            api.AddressOf(from, source.IsFolder),
            request =>
            {
                request.Headers.Add("Destination", api.AddressOf(target, source.IsFolder).AbsoluteUri);
                request.Headers.Add("Overwrite", overwrite ? "T" : "F");
                if (!move)
                    request.Headers.Add("Depth", "infinity");
            },
            cancellationToken
        );
        if (response.StatusCode is not (HttpStatusCode.Created or HttpStatusCode.NoContent))
            throw WebDavErrors.FromAnswer(response);
        return await storage.EntryAsync(target, cancellationToken) ?? source with { Path = target };
    }

    /// <summary>For good: a WebDAV server keeps nothing deleted.</summary>
    public async Task DeleteAsync(string full, CancellationToken cancellationToken)
    {
        var entry = await storage.EntryAsync(full, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item on the WebDAV server.");
        using var response = await api.SendAsync(
            HttpMethod.Delete,
            api.AddressOf(full, entry.IsFolder),
            _ => { },
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.MultiStatus)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Some of the folder's items were not deleted.");
        if (!response.IsSuccessStatusCode)
            throw WebDavErrors.FromAnswer(response);
    }

    /// <summary>
    /// Where an item goes by the choice for a name taken there: <see cref="RemoteErrorKind.Exists"/>, the next free
    /// name (<c>a (2).txt</c>, from one listing of the folder), or over the file there (never a folder);
    /// <c>Overwrite</c> is said only then.
    /// </summary>
    public async Task<(string Path, bool Overwrite)> PlaceAsync(
        string full,
        RemoteConflict conflict,
        bool isFolder,
        CancellationToken cancellationToken
    )
    {
        if (await storage.EntryAsync(full, cancellationToken) is not { } existing)
            return (full, false);
        if (conflict == RemoteConflict.Replace && !isFolder && !existing.IsFolder)
            return (full, true);
        var name = RemotePaths.NameOf(full);
        if (conflict != RemoteConflict.KeepBoth)
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{name}” is already there.");

        var parent = RemotePaths.Parent(full);
        var taken = (await api.PropFindAsync(parent, 1, cancellationToken) ?? [])
            .Select(e => RemotePaths.NameOf(e.Path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var free = FileNames.KeepBothNames(name, isFolder).FirstOrDefault(n => !taken.Contains(n))
            ?? throw new RemoteStorageException(RemoteErrorKind.Exists, $"No free name for “{name}”.");
        return (RemotePaths.Combine(parent, free), false);
    }

    /// <summary>Makes a folder; false when something is already there (<c>405</c>).</summary>
    private async Task<bool> MakeFolderAsync(string full, CancellationToken cancellationToken)
    {
        using var response = await api.SendAsync(
            MakeCollection,
            api.AddressOf(full, folder: true),
            _ => { },
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.MethodNotAllowed)
            return false;
        if (!response.IsSuccessStatusCode)
            throw WebDavErrors.FromAnswer(response);
        return true;
    }
}
