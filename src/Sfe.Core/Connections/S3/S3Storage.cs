using Otools.Net.Sfe.Core.Connections.Uploading;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// The files of an S3 bucket seen from a connection's root folder (a prefix of its keys): a folder listed a page of
/// 1,000 keys at a time with the service's continuation token, an item, its content whole or in part (<c>Range</c>);
/// changes (<see cref="S3Writes"/>) and uploads (<see cref="S3Uploads"/>, kept on the server's disk until sent). No
/// change cursor, thumbnails, trash, space or hash (an ETag is an MD5 only for some objects): SFE makes previews from
/// the content, and the index lists every folder (agents/docs/features/s3-connections.md).
/// </summary>
public sealed class S3Storage : IRemoteStorage
{
    private readonly S3Objects _objects;
    private readonly S3Places _places;
    private readonly S3Writes _writes;
    private readonly S3Uploads _uploads;
    private readonly HttpClient _http;
    private readonly string _root;

    /// <param name="api">Sends the signed requests.</param>
    /// <param name="spools">Keeps uploads on the server's disk until they are whole.</param>
    /// <param name="http">Made by <see cref="Outbound.OutboundPolicy"/> for the service's rule; disposed with
    /// this.</param>
    /// <param name="rootPath">The connection's root folder.</param>
    /// <param name="limits">Sizes and bounds (smaller in tests).</param>
    internal S3Storage(S3Api api, SpooledUploads spools, HttpClient http, string rootPath, S3Limits limits)
    {
        _objects = new S3Objects(api);
        _places = new S3Places(_objects);
        var copies = new S3Copies(_objects, limits);
        var trees = new S3Trees(_objects, copies, limits);
        _writes = new S3Writes(_objects, _places, trees, copies, limits);
        _uploads = new S3Uploads(spools, _objects, limits);
        _http = http;
        _root = rootPath;
    }

    /// <inheritdoc/>
    public async Task<RemotePage> ListAsync(string path, string? cursor, CancellationToken cancellationToken)
    {
        var full = Full(path);
        var prefix = S3Entry.PrefixOf(full);
        var page = await S3Listings.ListAsync(_objects.Api, prefix, true, cursor, cancellationToken);
        var empty = page.Objects.Count == 0 && page.Prefixes.Count == 0;
        if (cursor is null && empty && full.Length > 0)
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such folder in the S3 storage.");
        var folders = page.Prefixes.Select(p => p[prefix.Length..^1]).Where(IsShown).Select(n => Folder(full, n));
        var files = page
            .Objects.Where(o => o.Key.Length > prefix.Length && IsShown(o.Key[prefix.Length..]))
            .Select(o => ToItem(new S3Entry(o.Key, false, o.Size, o.Modified)));
        return new RemotePage([.. folders, .. files], page.Next);
    }

    /// <inheritdoc/>
    public async Task<RemoteItem?> GetAsync(string path, CancellationToken cancellationToken) =>
        await _places.EntryAsync(Full(path), cancellationToken) is { } entry ? ToItem(entry) : null;

    /// <inheritdoc/>
    public Task<RemoteContent> OpenReadAsync(string path, RemoteRange? range, CancellationToken cancellationToken) =>
        path.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.NotFound, "The connection's top is a folder.")
            : _objects.GetAsync(Full(path), range, cancellationToken);

    /// <inheritdoc/>
    public Task<string> BeginUploadAsync(string path, long length, CancellationToken cancellationToken) =>
        Task.FromResult(_uploads.Begin(length));

    /// <inheritdoc/>
    public Task AppendUploadAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        _uploads.AppendAsync(upload, offset, part, cancellationToken);

    /// <summary>
    /// Places the name (the folder must be there), then sends the file. The uploader's date is not kept: S3 dates an
    /// object by its writing.
    /// </summary>
    public async Task<RemoteItem> FinishUploadAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    )
    {
        var full = Full(target.Path);
        _uploads.CheckWhole(upload, target.Length);
        await _places.CheckFolderAsync(RemotePaths.Parent(full), cancellationToken);
        var key = await _places.PlaceAsync(full, target.Conflict, false, cancellationToken);
        await _uploads.SendAsync(upload, key, target.Length, cancellationToken);
        return ToItem(new S3Entry(key, false, target.Length, DateTime.UtcNow));
    }

    /// <inheritdoc/>
    public async Task<RemoteItem> CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        ToItem(await _writes.CreateFolderAsync(Full(path), cancellationToken));

    /// <inheritdoc/>
    public async Task<RemoteItem> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) => ToItem(await _writes.RelocateAsync(Source(from), Full(to), conflict, move: true, cancellationToken));

    /// <inheritdoc/>
    public async Task<RemoteItem> CopyAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) => ToItem(await _writes.RelocateAsync(Source(from), Full(to), conflict, move: false, cancellationToken));

    /// <inheritdoc/>
    public Task DeleteAsync(string path, CancellationToken cancellationToken) =>
        _writes.DeleteAsync(Source(path), cancellationToken);

    /// <inheritdoc/>
    public Task<RemoteContent?> ThumbnailAsync(string path, int size, CancellationToken cancellationToken) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, "S3 storages make no thumbnails.");

    /// <inheritdoc/>
    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, "S3 storages tell no changes.");

    /// <summary>S3 tells no space used or left.</summary>
    public Task<RemoteSpace?> SpaceAsync(CancellationToken cancellationToken) => Task.FromResult<RemoteSpace?>(null);

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _http.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// A name SFE can show and address: not empty (a key holding <c>//</c>), nor <c>.</c> or <c>..</c>, nor holding a
    /// character SFE's paths refuse. Other tools may write such keys; SFE leaves them out.
    /// </summary>
    private static bool IsShown(string name) =>
        name.Length > 0 && !name.Contains('/') && RemotePaths.Normalize(name) == name;

    private string Full(string path) => RemotePaths.Combine(_root, path);

    /// <summary>What is moved, copied or deleted: never the connection's top.</summary>
    private string Source(string path) =>
        path.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.NotFound, "The connection's top can't be changed.")
            : Full(path);

    private RemoteItem Folder(string full, string name) => ToItem(new S3Entry(RemotePaths.Combine(full, name), true));

    private RemoteItem ToItem(S3Entry entry)
    {
        var path = _root.Length == 0 ? entry.Path : entry.Path[_root.Length..].TrimStart('/');
        return new RemoteItem(
            path.Length == 0 ? "" : RemotePaths.NameOf(path),
            path,
            entry.IsFolder,
            entry.Size,
            entry.Modified
        );
    }
}
