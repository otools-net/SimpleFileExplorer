using System.Security.Cryptography;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Files.DiskAccess;

namespace Otools.Net.Sfe.Core.Connections.Uploading;

/// <summary>
/// The parts of uploads into a storage that takes a file in one request only (WebDAV's <c>PUT</c>): kept in a file of
/// the server, one per upload (<c>{id}.part</c> in a folder beside the setup code, readable by the server's account
/// only), until the last part; the provider then sends it whole and drops it. The id is the upload's session, so an
/// upload goes on after a restart. A file not written for <see cref="RemoteUploads.IdleLimit"/> is removed when an
/// upload starts (the upload's record is dropped then too).
/// </summary>
public sealed class SpooledUploads(string folder, TimeProvider? clock = null)
{
    /// <summary>The folder's name, beside the setup code.</summary>
    public const string FolderName = "connection-spools";

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>The folder's full path.</summary>
    public string Folder { get; } = folder;

    /// <summary>
    /// A new upload of <paramref name="length"/> bytes; <see cref="RemoteErrorKind.TooLarge"/> when the server's disk
    /// can't hold it.
    /// </summary>
    public string Begin(long length)
    {
        SecretFiles.CreatePrivateDirectory(Folder);
        RemoveIdle();
        if (DiskSpace.FreeBytes(Folder) is { } free && free < length)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.TooLarge,
                "The server's disk has no room to hold the file until it is sent."
            );
        }
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        SecretFiles.WriteAllText(PathOf(id), "");
        return id;
    }

    /// <summary>
    /// Adds a part at <paramref name="offset"/>; <see cref="RemoteErrorKind.WrongOffset"/> (with what is held) when
    /// the file doesn't end there.
    /// </summary>
    public async Task AppendAsync(string id, long offset, Stream part, CancellationToken cancellationToken)
    {
        await using var file = Open(id, FileMode.Open, FileAccess.Write);
        if (file.Length != offset)
        {
            throw new RemoteStorageException(RemoteErrorKind.WrongOffset, $"The upload is at {file.Length}.")
            {
                Offset = file.Length,
            };
        }
        file.Seek(0, SeekOrigin.End);
        try
        {
            await part.CopyToAsync(file, cancellationToken);
        }
        catch (IOException error)
        {
            // A part cut short or a full disk: what was written of it goes, so the part is sent again whole.
            file.SetLength(offset);
            throw new RemoteStorageException(RemoteErrorKind.Unavailable, "The part could not be kept.", inner: error);
        }
    }

    /// <summary>
    /// The upload's bytes, all parts sent: <see cref="RemoteErrorKind.Refused"/> when they are not
    /// <paramref name="length"/> bytes.
    /// </summary>
    public FileStream OpenRead(string id, long length)
    {
        var file = Open(id, FileMode.Open, FileAccess.Read);
        if (file.Length == length)
            return file;
        file.Dispose();
        throw new RemoteStorageException(RemoteErrorKind.Refused, "The upload does not hold all of the file yet.");
    }

    /// <summary>Forgets an upload whose file is made.</summary>
    public void Remove(string id)
    {
        if (IsId(id))
            Delete(PathOf(id));
    }

    /// <summary>Removes the files not written for <see cref="RemoteUploads.IdleLimit"/>; how many.</summary>
    public int RemoveIdle()
    {
        if (!Directory.Exists(Folder))
            return 0;
        var limit = _clock.GetUtcNow().UtcDateTime - RemoteUploads.IdleLimit;
        var removed = 0;
        foreach (var file in Directory.EnumerateFiles(Folder, "*.part"))
        {
            if (File.GetLastWriteTimeUtc(file) < limit && Delete(file))
                removed++;
        }
        return removed;
    }

    private FileStream Open(string id, FileMode mode, FileAccess access)
    {
        if (!IsId(id))
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such upload.");
        try
        {
            return new FileStream(PathOf(id), mode, access, FileShare.None, 81920, useAsync: true);
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such upload.");
        }
        catch (IOException error)
        {
            // Another part of the same upload is being written.
            throw new RemoteStorageException(RemoteErrorKind.Unavailable, "The upload is busy.", inner: error);
        }
    }

    private string PathOf(string id) => Path.Combine(Folder, id + ".part");

    private static bool IsId(string id) => id.Length == 32 && id.All(char.IsAsciiHexDigitLower);

    private static bool Delete(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
