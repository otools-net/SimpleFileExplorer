using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Otools.Net.Sfe.Client;

/// <summary>
/// Files and folders wherever they are: the library (<see cref="SfeClient.Files"/>) or a connection
/// (<see cref="SfeConnection.Files"/>), with the same calls, results and exceptions, so that a program written once
/// works on both. What a store can't do (<see cref="GetCapabilitiesAsync"/>) fails with
/// <see cref="SfeNotSupportedException"/> before the call. Paths are the store's, with <c>/</c>.
/// </summary>
public interface ISfeFileStore
{
    /// <summary>The connection whose files these are; null for the library.</summary>
    int? ConnectionId { get; }

    /// <summary>What this store can do (the library: everything but a provider's trash and content hash).</summary>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    Task<SfeFileStoreCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default);

    /// <summary>A folder's items, folders first, by name; fetched a page at a time as they are read.</summary>
    /// <param name="folder">The folder's path (<c>""</c>: the root).</param>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <exception cref="SfeNotFoundException">The folder isn't there, or the caller doesn't see it.</exception>
    IAsyncEnumerable<SfeItem> ListAsync(string folder, CancellationToken cancellationToken = default);

    /// <summary>A folder's items, folders first, in the order asked; fetched a page at a time.</summary>
    /// <param name="folder">The folder's path (<c>""</c>: the root).</param>
    /// <param name="options">The order and the size of the pages.</param>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <exception cref="SfeNotFoundException">The folder isn't there, or the caller doesn't see it.</exception>
    IAsyncEnumerable<SfeItem> ListAsync(
        string folder,
        SfeListOptions? options,
        CancellationToken cancellationToken = default
    );

    /// <summary>A file or folder as listings show it.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    /// <exception cref="SfeNotFoundException">It isn't there, or the caller doesn't see it.</exception>
    Task<SfeItem> GetAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Whether a file or folder is there and seen by the caller.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a file, or the part <paramref name="options"/> names, to <paramref name="destination"/>, and answers
    /// the bytes written; a cut-off goes on where it stopped when the store reads parts of files.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <param name="destination">Where its bytes are written, from the stream's position.</param>
    /// <param name="options">A part of the file, and progress; none: the whole file.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    /// <exception cref="SfeNotSupportedException">
    /// A part is asked of a store without <see cref="SfeFileStoreCapabilities.RangedReads"/>.
    /// </exception>
    Task<long> DownloadAsync(
        string path,
        Stream destination,
        SfeDownloadOptions? options = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>The content of a file from <paramref name="offset"/>, read as it comes; dispose it.</summary>
    /// <param name="path">The file's path.</param>
    /// <param name="offset">The first byte to read.</param>
    /// <param name="cancellationToken">Stops waiting for the server's answer.</param>
    /// <exception cref="SfeNotSupportedException">
    /// An offset is asked of a store without <see cref="SfeFileStoreCapabilities.RangedReads"/>.
    /// </exception>
    Task<Stream> OpenReadAsync(string path, long offset = 0, CancellationToken cancellationToken = default);

    /// <summary>Writes a zip of <paramref name="paths"/> to <paramref name="destination"/>; answers its name.</summary>
    /// <param name="paths">The files and folders (1 to the server's limit).</param>
    /// <param name="destination">Where the zip is written.</param>
    /// <param name="progress">Told the bytes written so far.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    Task<string> DownloadZipAsync(
        IEnumerable<string> paths,
        Stream destination,
        IProgress<long>? progress = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Uploads <paramref name="content"/> as the file <paramref name="path"/> (its folder must exist), and answers
    /// the new file; null when the name was taken and <see cref="SfeUploadOptions.Conflicts"/> said Skip.
    /// </summary>
    /// <param name="path">The new file's path.</param>
    /// <param name="content">Its bytes, from the stream's position.</param>
    /// <param name="options">Name clashes, size, date, progress; none: the defaults.</param>
    /// <param name="cancellationToken">Stops the upload.</param>
    /// <exception cref="SfeNotSupportedException">
    /// The store has no <see cref="SfeFileStoreCapabilities.Uploads"/>.
    /// </exception>
    Task<SfeItem?> UploadAsync(
        string path,
        Stream content,
        SfeUploadOptions? options = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Uploads a folder of this computer, with everything in it, into <paramref name="targetFolder"/> (as a folder of
    /// its name there), and answers the files made.
    /// </summary>
    /// <param name="localFolder">The folder on this computer.</param>
    /// <param name="targetFolder">The store's folder it goes into.</param>
    /// <param name="options">Name clashes and progress (of all the files); none: the defaults.</param>
    /// <param name="cancellationToken">Stops the upload (the files already made stay).</param>
    /// <exception cref="SfeNotSupportedException">
    /// The store has no <see cref="SfeFileStoreCapabilities.Uploads"/>.
    /// </exception>
    Task<IReadOnlyList<SfeItem>> UploadFolderAsync(
        string localFolder,
        string targetFolder,
        SfeUploadOptions? options = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>Makes the folder <paramref name="path"/> (its parent must exist) and answers it.</summary>
    /// <param name="path">The new folder's path.</param>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    /// <exception cref="SfeConflictException"><c>file-exists</c>: something of that name is there.</exception>
    Task<SfeItem> CreateFolderAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Renames a file or folder in its folder, and answers it.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="newName">Its new name (a name, not a path).</param>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    /// <exception cref="SfeConflictException"><c>file-exists</c>: the name is taken.</exception>
    Task<SfeItem> RenameAsync(string path, string newName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes files and folders into a trash (SFE's, <see cref="SfeFileStoreCapabilities.Trash"/>, or the
    /// provider's own, <see cref="SfeFileStoreCapabilities.OwnTrash"/>), and answers what became of each.
    /// </summary>
    /// <param name="paths">What to delete.</param>
    /// <param name="cancellationToken">Stops waiting for the server.</param>
    Task<IReadOnlyList<SfeDeleteResult>> DeleteAsync(
        IEnumerable<string> paths,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Moves files and folders into a folder of this store, and answers the job (<see cref="SfeJob.WaitAsync"/>;
    /// one a provider did at once has ended already).
    /// </summary>
    /// <param name="paths">What to move.</param>
    /// <param name="targetFolder">Where to.</param>
    /// <param name="options">Name clashes and folder access; none: the defaults (clashes asked).</param>
    /// <param name="cancellationToken">Stops waiting for the server (not the job).</param>
    /// <exception cref="SfeNotSupportedException">
    /// The store has no <see cref="SfeFileStoreCapabilities.Moves"/>.
    /// </exception>
    Task<SfeJob> MoveAsync(
        IEnumerable<string> paths,
        string targetFolder,
        SfeJobOptions? options = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Copies files and folders into a folder of this store, and answers the job (<see cref="SfeJob.WaitAsync"/>;
    /// one a provider did at once has ended already).
    /// </summary>
    /// <param name="paths">What to copy.</param>
    /// <param name="targetFolder">Where to.</param>
    /// <param name="options">Name clashes and tags; none: the defaults (clashes asked).</param>
    /// <param name="cancellationToken">Stops waiting for the server (not the job).</param>
    /// <exception cref="SfeNotSupportedException">
    /// The store has no <see cref="SfeFileStoreCapabilities.Copies"/>.
    /// </exception>
    Task<SfeJob> CopyAsync(
        IEnumerable<string> paths,
        string targetFolder,
        SfeJobOptions? options = null,
        CancellationToken cancellationToken = default
    );
}
