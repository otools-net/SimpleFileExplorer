using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The folders already found by path, for the whole server: a path of a connection costs one query per part the
/// first time, none for <see cref="Lifetime"/> after. By account (a hash of its refresh token) and path from the top
/// of the account's tree (<c>My Drive/Photos</c>). A folder moved or renamed at Google is still found at its old
/// path until then. At most <see cref="MaxFolders"/>.
/// </summary>
internal sealed class DriveFolderIds(TimeProvider clock)
{
    public const int MaxFolders = 10_000;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private readonly ConcurrentDictionary<
        (string Account, string Path),
        (DriveFolder Folder, DateTimeOffset Until)
    > _folders = new();

    public DriveFolder? Find(string account, string path) =>
        _folders.TryGetValue((account, path), out var kept) && kept.Until > clock.GetUtcNow() ? kept.Folder : null;

    public void Keep(string account, string path, DriveFolder folder)
    {
        var now = clock.GetUtcNow();
        if (_folders.Count >= MaxFolders)
            Prune(now);
        _folders[(account, path)] = (folder, now + Lifetime);
    }

    /// <summary>
    /// Forgets the folder at <paramref name="path"/> and those inside it (moved, renamed, trashed): a walk over at
    /// most <see cref="MaxFolders"/>.
    /// </summary>
    public void ForgetTree(string account, string path)
    {
        foreach (var key in _folders.Keys)
        {
            if (key.Account == account && RemotePaths.IsInTree(key.Path, path, StringComparison.Ordinal))
                _folders.TryRemove(key, out _);
        }
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var (key, kept) in _folders)
        {
            if (kept.Until <= now)
                _folders.TryRemove(key, out _);
        }
        if (_folders.Count >= MaxFolders)
            _folders.Clear();
    }
}
