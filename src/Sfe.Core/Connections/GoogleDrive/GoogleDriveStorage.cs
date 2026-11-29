using System.Net;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The files of a Google Drive account seen from a connection's root folder: My Drive and the shared drives
/// (<see cref="DrivePaths"/>), items by the names <see cref="DriveNames"/> shows. Reads only for now: listing in
/// pages, an item, its content whole or in part, the space; changes, uploads and thumbnails come with the next steps
/// of release 2.0 (agents/docs/features/google-drive.md) and are refused as not supported until then.
/// </summary>
public sealed class GoogleDriveStorage : IRemoteStorage
{
    private readonly GoogleDriveApi _api;
    private readonly DrivePaths _paths;
    private readonly HttpClient _http;
    private readonly string _root;

    /// <param name="http">Made by <see cref="OutboundPolicy"/> for <see cref="GoogleDriveProvider.Rule"/>; disposed
    /// with this.</param>
    internal GoogleDriveStorage(GoogleDriveApi api, DrivePaths paths, HttpClient http, string rootPath)
    {
        _api = api;
        _paths = paths;
        _http = http;
        _root = rootPath;
    }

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

    public async Task<RemoteItem?> GetAsync(string path, CancellationToken cancellationToken) =>
        await _paths.EntryAsync(Full(path), cancellationToken) is { } entry ? ToItemAt(path, entry) : null;

    public async Task<RemoteContent> OpenReadAsync(string path, RemoteRange? range, CancellationToken cancellationToken)
    {
        var file = (await _paths.EntryAsync(Full(path), cancellationToken))?.File;
        if (file is null || file.IsFolder)
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such file in Google Drive.");
        if (!file.Downloadable)
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "Google's own documents (Docs, Sheets, Slides…) can't be downloaded from SFE yet."
            );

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

    public async Task<RemoteSpace?> SpaceAsync(CancellationToken cancellationToken)
    {
        var about = await _api.AboutAsync("storageQuota(limit,usage)", cancellationToken);
        return about.StorageQuota is { Usage: { } used } quota ? new RemoteSpace(used, quota.Limit) : null;
    }

    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken) =>
        throw NotYet("Following Google Drive's changes");

    public Task<RemoteContent?> ThumbnailAsync(string path, int size, CancellationToken cancellationToken) =>
        throw NotYet("Google Drive's thumbnails");

    public Task<string> BeginUploadAsync(CancellationToken cancellationToken) => throw NotYet("Uploads");

    public Task AppendUploadAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        throw NotYet("Uploads");

    public Task<RemoteItem> FinishUploadAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    ) => throw NotYet("Uploads");

    public Task<RemoteItem> CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        throw NotYet("New folders");

    public Task<RemoteItem> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) => throw NotYet("Moves");

    public Task<RemoteItem> CopyAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    ) => throw NotYet("Copies");

    public Task DeleteAsync(string path, CancellationToken cancellationToken) => throw NotYet("Deletes");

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

    private static RemoteItem ToItemAt(string path, DriveEntry entry)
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

    private string Full(string path) =>
        _root.Length == 0 ? path
        : path.Length == 0 ? _root
        : $"{_root}/{path}";

    private static RemoteStorageException NotYet(string what) =>
        new(RemoteErrorKind.NotSupported, $"{what}: not in SFE's Google Drive connections yet.");
}
