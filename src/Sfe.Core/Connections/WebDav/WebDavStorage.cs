using System.Net;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Uploading;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// The files of a WebDAV server seen from a connection's root folder (below the address typed): a folder listed whole
/// by one <c>PROPFIND</c> (depth 1), an item, its content whole or in part (<c>Range</c>), the space when the server
/// tells it (RFC 4331); changes (<see cref="WebDavWrites"/>) and uploads (<see cref="WebDavUploads"/>, kept on the
/// server's disk until sent in one <c>PUT</c>). No change cursor; no thumbnails and no trash (a delete is for good),
/// but on a Nextcloud: there items have ids and permissions, pictures previews (<see cref="NextcloudPreviews"/>), and
/// a delete goes to its trash (agents/docs/features/webdav.md, nextcloud.md).
/// </summary>
public sealed class WebDavStorage : IRemoteStorage
{
    private readonly WebDavApi _api;
    private readonly WebDavWrites _writes;
    private readonly WebDavUploads _uploads;
    private readonly HttpClient _http;
    private readonly string _root;
    private readonly NextcloudPreviews? _previews;

    /// <param name="api">Sends the WebDAV requests, signed in.</param>
    /// <param name="spools">Keeps uploads on the server's disk until they are whole.</param>
    /// <param name="http">Made by <see cref="OutboundPolicy"/> for the server's rule; disposed with this.</param>
    /// <param name="rootPath">The connection's root folder.</param>
    /// <param name="previews">A Nextcloud's; null for a plain WebDAV server.</param>
    internal WebDavStorage(
        WebDavApi api,
        SpooledUploads spools,
        HttpClient http,
        string rootPath,
        NextcloudPreviews? previews = null
    )
    {
        _api = api;
        _previews = previews;
        _root = rootPath;
        _writes = new WebDavWrites(api, this);
        _uploads = new WebDavUploads(api, spools, _writes);
        _http = http;
    }

    /// <inheritdoc/>
    public async Task<RemotePage> ListAsync(string path, string? cursor, CancellationToken cancellationToken)
    {
        var full = Full(path);
        var entries = await _api.PropFindAsync(full, 1, cancellationToken);
        if (entries?.FirstOrDefault(e => e.Path == full) is not { IsFolder: true })
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such folder on the WebDAV server.");
        var items = entries
            .Where(e => e.Path != full && RemotePaths.Parent(e.Path) == full)
            .DistinctBy(e => e.Path)
            .Select(ToItem);
        return new RemotePage([.. items], null);
    }

    /// <inheritdoc/>
    public async Task<RemoteItem?> GetAsync(string path, CancellationToken cancellationToken) =>
        await EntryAsync(Full(path), cancellationToken) is { } entry ? ToItem(entry) : null;

    /// <inheritdoc/>
    public async Task<RemoteContent> OpenReadAsync(string path, RemoteRange? range, CancellationToken cancellationToken)
    {
        var response = await _api.SendAsync(
            HttpMethod.Get,
            _api.AddressOf(Full(path)),
            request =>
            {
                if (range is not null)
                    request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(range.From, range.To);
            },
            cancellationToken
        );
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.PartialContent))
        {
            using (response)
                throw WebDavErrors.FromAnswer(response);
        }
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var headers = response.Content.Headers;
        if (response.StatusCode == HttpStatusCode.OK)
            return new RemoteContent(stream, headers.ContentLength, headers.ContentLength, ContentType: Type(headers));
        var served = headers.ContentRange is { From: { } from, To: { } to } ? new RemoteRange(from, to) : range;
        return new RemoteContent(stream, headers.ContentLength, headers.ContentRange?.Length, served, Type(headers));
    }

    /// <inheritdoc/>
    public Task<string> BeginUploadAsync(string path, long length, CancellationToken cancellationToken) =>
        Task.FromResult(_uploads.Begin(length));

    /// <inheritdoc/>
    public Task AppendUploadAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        _uploads.AppendAsync(upload, offset, part, cancellationToken);

    /// <inheritdoc/>
    public async Task<RemoteItem> FinishUploadAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    ) => ToItem(await _uploads.FinishAsync(upload, Full(target.Path), target, cancellationToken));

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
        path.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.Refused, "The connection's top can't be deleted.")
            : _writes.DeleteAsync(Full(path), cancellationToken);

    /// <inheritdoc/>
    public async Task<RemoteContent?> ThumbnailAsync(string path, int size, CancellationToken cancellationToken)
    {
        if (_previews is null)
            throw new RemoteStorageException(RemoteErrorKind.NotSupported, "WebDAV servers make no thumbnails.");
        return await EntryAsync(Full(path), cancellationToken) is { } entry
            ? await _previews.GetAsync(entry, size, cancellationToken)
            : null;
    }

    /// <inheritdoc/>
    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken) =>
        throw new RemoteStorageException(RemoteErrorKind.NotSupported, "WebDAV servers tell no changes.");

    /// <summary>The quota of the connection's top, when the server tells it (RFC 4331); null otherwise.</summary>
    public async Task<RemoteSpace?> SpaceAsync(CancellationToken cancellationToken)
    {
        var entry = (await _api.PropFindAsync(_root, 0, cancellationToken, quota: true))?.FirstOrDefault();
        if (entry?.QuotaUsed is not { } used)
            return null;
        // A negative or missing number of bytes left: no limit told.
        return new RemoteSpace(used, entry.QuotaAvailable is { } left and >= 0 ? used + left : null);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _http.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>The item at a path from the address (the root folder included); null when nothing is there.</summary>
    internal async Task<WebDavEntry?> EntryAsync(string full, CancellationToken cancellationToken) =>
        (await _api.PropFindAsync(full, 0, cancellationToken))?.FirstOrDefault(e => e.Path == full);

    private string Full(string path) => RemotePaths.Combine(_root, path);

    /// <summary>What is moved or copied: never the connection's top.</summary>
    private string Source(string path) =>
        path.Length == 0
            ? throw new RemoteStorageException(RemoteErrorKind.NotFound, "The connection's top can't be moved.")
            : Full(path);

    private string Relative(string full) => _root.Length == 0 ? full : full[_root.Length..].TrimStart('/');

    private RemoteItem ToItem(WebDavEntry entry)
    {
        var path = Relative(entry.Path);
        return new(
            path.Length == 0 ? "" : RemotePaths.NameOf(path),
            path,
            entry.IsFolder,
            entry.Length,
            entry.Modified,
            entry.Id,
            ReadOnly: NextcloudPermissions.IsReadOnly(entry)
        );
    }

    private static string? Type(System.Net.Http.Headers.HttpContentHeaders headers) => headers.ContentType?.MediaType;
}
