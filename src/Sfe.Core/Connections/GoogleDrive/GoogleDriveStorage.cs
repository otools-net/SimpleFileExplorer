using System.Net;
using Otools.Net.Sfe.Core.Connections.Outbound;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The files of a Google Drive account seen from a connection's root folder: My Drive and the shared drives
/// (<see cref="DrivePaths"/>), items by the names <see cref="DriveNames"/> shows: listing in pages, an item, its
/// content whole or in part, the space; changes (<see cref="DriveWrites"/>) and uploads (<see cref="DriveUploads"/>);
/// thumbnails (<see cref="DriveThumbnails"/>) and the changes made at Google (<see cref="DriveChanges"/>).
/// </summary>
public sealed class GoogleDriveStorage : IRemoteStorage
{
    private readonly GoogleDriveApi _api;
    private readonly DrivePaths _paths;
    private readonly DriveWrites _writes;
    private readonly DriveUploads _uploads;
    private readonly DriveThumbnails _thumbnails;
    private readonly DriveChanges _changes;
    private readonly HttpClient _http;
    private readonly string _root;

    /// <param name="api">Calls Drive's API.</param>
    /// <param name="paths">Finds the item at a path of the account's tree.</param>
    /// <param name="http">Made by <see cref="OutboundPolicy"/> for <see cref="GoogleDriveProvider.Rule"/>; disposed
    /// with this.</param>
    /// <param name="rootPath">The connection's root folder.</param>
    internal GoogleDriveStorage(GoogleDriveApi api, DrivePaths paths, HttpClient http, string rootPath)
    {
        _api = api;
        _paths = paths;
        _writes = new DriveWrites(api, paths);
        _uploads = new DriveUploads(api, paths, _writes);
        _thumbnails = new DriveThumbnails(api);
        _changes = new DriveChanges(api, paths, rootPath);
        _http = http;
        _root = rootPath;
    }

    /// <inheritdoc/>
    public async Task<RemotePage> ListAsync(string path, string? cursor, CancellationToken cancellationToken)
    {
        var full = Full(path);
        if (full.Length == 0)
        {
            RemoteItem[] tops = [Top(path, DrivePaths.MyDrive, "root", false), Top(path, DrivePaths.SharedDrives)];
            return new RemotePage(tops, null);
        }
        if (full == DrivePaths.SharedDrives)
        {
            var drives = await _paths.SharedDrivesAsync(cancellationToken);
            return new RemotePage([.. drives.Select(d => Top(path, d.Name, d.Folder!.Id, d.ReadOnly))], null);
        }

        var folder = await _paths.FolderAsync(full, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such folder in Google Drive.");
        return await PageAsync(path, folder, DriveListCursor.Read(cursor), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<RemoteItem?> GetAsync(string path, CancellationToken cancellationToken) =>
        await _paths.EntryAsync(Full(path), cancellationToken) is { } entry ? ToItemAt(path, entry) : null;

    /// <inheritdoc/>
    public async Task<RemoteContent> OpenReadAsync(string path, RemoteRange? range, CancellationToken cancellationToken)
    {
        var file = (await _paths.EntryAsync(Full(path), cancellationToken))?.File;
        if (file is null || file.IsFolder)
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such file in Google Drive.");
        if (!file.Downloadable)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "Google's own documents (Docs, Sheets, Slides…) can't be downloaded from SFE yet."
            );
        }

        var response = await _api.DownloadAsync(file.Id, range, cancellationToken);
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var length = response.Content.Headers.ContentLength;
        if (response.StatusCode != HttpStatusCode.PartialContent)
            return new RemoteContent(stream, length ?? file.Size, file.Size);
        var served = response.Content.Headers.ContentRange is { From: { } from, To: { } to }
            ? new RemoteRange(from, to)
            : range;
        return new RemoteContent(stream, length, file.Size, served);
    }

    /// <inheritdoc/>
    public async Task<RemoteSpace?> SpaceAsync(CancellationToken cancellationToken)
    {
        var about = await _api.AboutAsync("storageQuota(limit,usage)", cancellationToken);
        return about.StorageQuota is { Usage: { } used } quota ? new RemoteSpace(used, quota.Limit) : null;
    }

    /// <inheritdoc/>
    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken) =>
        cursor is null ? _changes.StartAsync(cancellationToken) : _changes.ReadAsync(cursor, cancellationToken);

    /// <inheritdoc/>
    public async Task<RemoteContent?> ThumbnailAsync(string path, int size, CancellationToken cancellationToken)
    {
        if (await ThumbnailOfAsync(path, size, cancellationToken) is not { } thumbnail)
            return null;
        var bytes = thumbnail.Bytes;
        return new RemoteContent(
            new MemoryStream(bytes),
            bytes.Length,
            bytes.Length,
            ContentType: thumbnail.ContentType
        );
    }

    /// <summary>One after the other (Drive has no batch of thumbnails), with the size and length Drive tells.</summary>
    public async Task<IReadOnlyList<RemoteThumbnail?>> ThumbnailsAsync(
        IReadOnlyList<string> paths,
        int size,
        CancellationToken cancellationToken
    )
    {
        var thumbnails = new List<RemoteThumbnail?>(paths.Count);
        foreach (var path in paths)
            thumbnails.Add(await ThumbnailOfAsync(path, size, cancellationToken));
        return thumbnails;
    }

    /// <inheritdoc/>
    public Task<string> BeginUploadAsync(string path, long length, CancellationToken cancellationToken) =>
        _uploads.BeginAsync(Below(path), length, cancellationToken);

    /// <inheritdoc/>
    public Task AppendUploadAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        _uploads.AppendAsync(upload, offset, part, cancellationToken);

    /// <inheritdoc/>
    public async Task<RemoteItem> FinishUploadAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    )
    {
        var file = await _uploads.FinishAsync(upload, target with { Path = Below(target.Path) }, cancellationToken);
        return Written(target.Path, file);
    }

    /// <inheritdoc/>
    public async Task<RemoteItem> CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        Written(path, await _writes.CreateFolderAsync(Below(path), cancellationToken));

    /// <inheritdoc/>
    public async Task<RemoteItem> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    )
    {
        // An item moved onto itself keeps the name it is shown by (a duplicate's carries its id).
        if (from == to)
            return await GetAsync(to, cancellationToken) ?? throw NotFound();
        return Written(to, await _writes.MoveAsync(Below(from), Below(to), conflict, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<RemoteItem> CopyAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) => Written(to, await _writes.CopyAsync(Below(from), Below(to), conflict, cancellationToken));

    /// <inheritdoc/>
    public Task DeleteAsync(string path, CancellationToken cancellationToken) =>
        _writes.DeleteAsync(Below(path), cancellationToken);

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _http.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// A page of a folder, by name. Items of one name must be shown in one page to be told apart, so the last
    /// run of close names (<see cref="DriveNames.RunKey"/>) waits in the cursor for the next page.
    /// </summary>
    private async Task<RemotePage> PageAsync(
        string path,
        DriveFolder folder,
        DriveListCursor? cursor,
        CancellationToken cancellationToken
    )
    {
        var page = await _api.ChildrenAsync(folder, null, cursor?.Token, cancellationToken);
        var files = (cursor?.Held ?? []).Concat(page.Files ?? []).ToList();
        var held = new List<DriveFile>();
        if (page.NextPageToken is not null && LastRunStart(files) is var start and > 0)
        {
            held = files[start..];
            files = files[..start];
        }

        var shown = DriveNames.Shown([.. files.Select(f => (f.Id, f.Name))]);
        var items = files.Select(
            (file, i) => ToItem(path, new DriveEntry(shown[i], null, file, DrivePaths.ReadOnlyOf(file)))
        );
        var next = page.NextPageToken is { } token ? new DriveListCursor(token, held).Write() : null;
        return new RemotePage([.. items], next);
    }

    /// <summary>Where the last run of close names starts; 0 when the page is one run (shown as it is).</summary>
    private static int LastRunStart(List<DriveFile> files)
    {
        if (files.Count == 0)
            return 0;
        var key = DriveNames.RunKey(files[^1].Name);
        var start = files.Count - 1;
        while (start > 0 && DriveNames.RunKey(files[start - 1].Name) == key)
            start--;
        return start;
    }

    private static RemoteItem Top(string path, string name, string? id = null, bool readOnly = true) =>
        new(name, RemotePaths.Combine(path, name), IsFolder: true, Id: id, ReadOnly: readOnly);

    private static RemoteItem ToItem(string folder, DriveEntry entry) =>
        ToItemAt(RemotePaths.Combine(folder, entry.Name), entry);

    internal static RemoteItem ToItemAt(string path, DriveEntry entry)
    {
        var file = entry.File;
        if (file is null)
            return new RemoteItem(entry.Name, path, IsFolder: true, Id: entry.Folder?.Id, ReadOnly: entry.ReadOnly);
        return new RemoteItem(
            entry.Name,
            path,
            file.IsFolder,
            file.IsFolder ? null : file.Size,
            file.ModifiedTime?.ToUniversalTime(),
            file.Id,
            file.Md5Checksum,
            file.IsFolder || file.Downloadable,
            entry.ReadOnly
        );
    }

    /// <summary>
    /// An item written for <paramref name="asked"/>, in its folder by the name it got: never shared with another
    /// item (<see cref="DriveWrites.PlaceAsync"/>), so shown as it is.
    /// </summary>
    private static RemoteItem Written(string asked, DriveFile file)
    {
        var shown = DriveNames.Shown([(file.Id, file.Name)])[0];
        var entry = new DriveEntry(shown, null, file, DrivePaths.ReadOnlyOf(file));
        return ToItemAt(RemotePaths.Combine(RemotePaths.Parent(asked), shown), entry);
    }

    private async Task<RemoteThumbnail?> ThumbnailOfAsync(string path, int size, CancellationToken cancellationToken)
    {
        var file = (await _paths.EntryAsync(Full(path), cancellationToken))?.File;
        return file is null ? null : await _thumbnails.GetAsync(file, size, cancellationToken);
    }

    private static RemoteStorageException NotFound() => new(RemoteErrorKind.NotFound, "No such item in Google Drive.");

    /// <summary>
    /// The full path of an item below the connection's top folder, which is never changed through it.
    /// </summary>
    private string Below(string path) =>
        path.Length > 0
            ? Full(path)
            : throw new RemoteStorageException(
                RemoteErrorKind.NotFound,
                "The connection's top folder can't be changed."
            );

    private string Full(string path) =>
        _root.Length == 0 ? path
        : path.Length == 0 ? _root
        : $"{_root}/{path}";
}
