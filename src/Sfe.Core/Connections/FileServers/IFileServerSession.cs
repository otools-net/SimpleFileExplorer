namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// One signed-in session with a file server speaking a protocol of files and folders by path (SFTP, FTP), as
/// <see cref="FileServerStorage"/> needs it: the protocol's own calls, nothing decided. Paths are the server's,
/// absolute (<c>/home/ann/Photos</c>). Failures are <see cref="RemoteStorageException"/>s; a missing item is
/// <see cref="RemoteErrorKind.NotFound"/>. Tests give an in-memory one (agents/docs/features/sftp.md).
/// </summary>
public interface IFileServerSession : IAsyncDisposable
{
    /// <summary>The folder the server starts the account in (its home), absolute.</summary>
    string Home { get; }

    /// <summary>
    /// The connection to the server still holds: false once it was closed (by either side, or lost), so the session
    /// is not reused and an operation that failed on it is tried again on a new one (<see cref="RecoveringSession"/>).
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    /// The items of a folder, without <c>.</c> and <c>..</c>; a link shows what it points at (a broken one is left
    /// out) with <see cref="FileServerEntry.IsLink"/> set.
    /// </summary>
    Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken);

    /// <summary>The item at a path; null when nothing is there.</summary>
    Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken);

    /// <summary>A file's bytes from <paramref name="offset"/> to its end; disposing the stream ends the read.</summary>
    Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken);

    /// <summary>
    /// Writes into a file from <paramref name="offset"/>: at 0 the file is made (emptied when it is there), else it
    /// must hold that many bytes already. The bytes are there once the stream is disposed.
    /// </summary>
    Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken);

    /// <summary>Makes a folder; its parent is there.</summary>
    Task CreateFolderAsync(string path, CancellationToken cancellationToken);

    /// <summary>Moves or renames an item; nothing may be at <paramref name="to"/>.</summary>
    Task RenameAsync(string from, string to, CancellationToken cancellationToken);

    /// <summary>Deletes a file, or a link (never what it points at).</summary>
    Task DeleteFileAsync(string path, CancellationToken cancellationToken);

    /// <summary>Deletes an empty folder.</summary>
    Task DeleteFolderAsync(string path, CancellationToken cancellationToken);

    /// <summary>Sets a file's modification date (UTC).</summary>
    Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken);

    /// <summary>The space of the disk holding <paramref name="path"/>; null when the server doesn't tell.</summary>
    Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken);
}
