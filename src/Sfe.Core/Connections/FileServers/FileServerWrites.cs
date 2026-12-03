using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// Changes on a file server, by paths of the connection: new folders, moves and renames (the protocol's rename), and
/// deletes, for good (a file server keeps nothing deleted), a folder's items one by one, links deleted as links. A name
/// taken is checked before writing (<see cref="PlaceAsync"/>): the protocols' renames refuse or replace by server.
/// </summary>
internal sealed class FileServerWrites(FileServerTree tree)
{
    /// <summary>A new folder; <see cref="RemoteErrorKind.Exists"/> when something is there.</summary>
    public async Task<RemoteItem> CreateFolderAsync(string path, CancellationToken cancellationToken)
    {
        if (await tree.EntryAsync(path, cancellationToken) is not null)
            throw Taken(path);
        var session = await tree.SessionAsync(cancellationToken);
        await session.CreateFolderAsync(tree.Full(path), cancellationToken);
        return await tree.ItemAsync(path, cancellationToken);
    }

    /// <summary>The folder at <paramref name="path"/>, made with those missing above it (uploads).</summary>
    public async Task EnsureFolderAsync(string path, CancellationToken cancellationToken)
    {
        if (path.Length == 0 || await IsFolderAsync(path, cancellationToken))
            return;
        await EnsureFolderAsync(RemotePaths.Parent(path), cancellationToken);
        var session = await tree.SessionAsync(cancellationToken);
        try
        {
            await session.CreateFolderAsync(tree.Full(path), cancellationToken);
        }
        catch (RemoteStorageException)
        {
            // Made meanwhile by another upload into the same folder: there it is.
            if (!await IsFolderAsync(path, cancellationToken))
                throw;
        }
    }

    /// <summary>Moves or renames an item.</summary>
    public async Task<RemoteItem> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    )
    {
        var source = await tree.EntryAsync(from, cancellationToken) ?? throw tree.Missing();
        if (source.IsFolder && to != from && RemotePaths.IsInTree(to, from, StringComparison.Ordinal))
            throw new RemoteStorageException(RemoteErrorKind.Refused, "A folder cannot go into itself.");
        if (to == from)
            return FileServerTree.ItemOf(from, source);

        // A rename changing the case only meets itself on a server ignoring case: not a clash.
        var (target, replace) = to.Equals(from, StringComparison.OrdinalIgnoreCase)
            ? (to, false)
            : await PlaceAsync(to, conflict, source.IsFolder, cancellationToken);
        await RenameAsync(from, target, replace, cancellationToken);
        return await tree.ItemAsync(target, cancellationToken);
    }

    /// <summary>
    /// Renames <paramref name="from"/> to <paramref name="to"/>, the file there deleted first with
    /// <paramref name="replace"/> (the protocols' renames don't all replace).
    /// </summary>
    public async Task RenameAsync(string from, string to, bool replace, CancellationToken cancellationToken)
    {
        var session = await tree.SessionAsync(cancellationToken);
        if (replace)
            await session.DeleteFileAsync(tree.Full(to), cancellationToken);
        await session.RenameAsync(tree.Full(from), tree.Full(to), cancellationToken);
    }

    /// <summary>For good: a file, a link, or a folder with everything in it.</summary>
    public async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        var entry = await tree.EntryAsync(path, cancellationToken) ?? throw tree.Missing();
        var session = await tree.SessionAsync(cancellationToken);
        if (entry.IsFolder && !entry.IsLink)
            await DeleteTreeAsync(session, tree.Full(path), cancellationToken);
        else
            await session.DeleteFileAsync(tree.Full(path), cancellationToken);
    }

    /// <summary>
    /// Where an item goes by the choice for a name taken there: <see cref="RemoteErrorKind.Exists"/>, the next free
    /// name (<c>a (2).txt</c>, from one listing of the folder), or over the file there (never a folder):
    /// <c>Replace</c> is true only then.
    /// </summary>
    public async Task<(string Path, bool Replace)> PlaceAsync(
        string path,
        RemoteConflict conflict,
        bool isFolder,
        CancellationToken cancellationToken
    )
    {
        if (await tree.EntryAsync(path, cancellationToken) is not { } existing)
            return (path, false);
        if (conflict == RemoteConflict.Replace && !isFolder && !existing.IsFolder)
            return (path, true);
        if (conflict != RemoteConflict.KeepBoth)
            throw Taken(path);

        var parent = RemotePaths.Parent(path);
        var session = await tree.SessionAsync(cancellationToken);
        var taken = (await session.ListAsync(tree.Full(parent), cancellationToken))
            .Select(e => e.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = RemotePaths.NameOf(path);
        var free = FileNames.KeepBothNames(name, isFolder).FirstOrDefault(n => !taken.Contains(n))
            ?? throw new RemoteStorageException(RemoteErrorKind.Exists, $"No free name for “{name}”.");
        return (RemotePaths.Combine(parent, free), false);
    }

    private static async Task DeleteTreeAsync(
        IFileServerSession session,
        string folder,
        CancellationToken cancellationToken
    )
    {
        foreach (var entry in await session.ListAsync(folder, cancellationToken))
        {
            var full = folder.EndsWith('/') ? folder + entry.Name : $"{folder}/{entry.Name}";
            if (entry.IsFolder && !entry.IsLink)
                await DeleteTreeAsync(session, full, cancellationToken);
            else
                await session.DeleteFileAsync(full, cancellationToken);
        }
        await session.DeleteFolderAsync(folder, cancellationToken);
    }

    private async Task<bool> IsFolderAsync(string path, CancellationToken cancellationToken)
    {
        if (await tree.EntryAsync(path, cancellationToken) is not { } entry)
            return false;
        return entry.IsFolder
            ? true
            : throw new RemoteStorageException(
                RemoteErrorKind.Exists,
                $"A file is named “{RemotePaths.NameOf(path)}”."
            );
    }

    private static RemoteStorageException Taken(string path) =>
        new(RemoteErrorKind.Exists, $"“{RemotePaths.NameOf(path)}” is already there.");
}
