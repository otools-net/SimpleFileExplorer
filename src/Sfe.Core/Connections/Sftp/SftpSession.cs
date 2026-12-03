using Otools.Net.Sfe.Core.Connections.FileServers;
using Renci.SshNet;
using Renci.SshNet.Sftp;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// An SFTP session over SSH.NET's <see cref="SftpClient"/>, connected and signed in by <see cref="SftpConnector"/>.
/// Links are shown as what they point at (SFTP lists a link as a link): a folder when it lists, else a file when it
/// opens, else left out.
/// </summary>
internal sealed class SftpSession(SftpClient client) : IFileServerSession
{
    public string Home { get; } = client.WorkingDirectory;

    public bool IsOpen => client.IsConnected;

    public Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(() => ReadFolderAsync(folder, cancellationToken));

    public async Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken)
    {
        ISftpFile? file;
        try
        {
            file = await SftpErrors.RunAsync(() => client.GetAsync(path, cancellationToken));
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.NotFound)
        {
            return null;
        }
        return file.IsSymbolicLink ? await FollowAsync(file, cancellationToken) : EntryOf(file);
    }

    public Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken) =>
        OpenAsync(path, FileMode.Open, FileAccess.Read, offset, cancellationToken);

    public async Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken)
    {
        if (offset == 0)
            return await OpenAsync(path, FileMode.Create, FileAccess.Write, 0, cancellationToken);
        try
        {
            return await OpenAsync(path, FileMode.Open, FileAccess.Write, offset, cancellationToken);
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.Refused)
        {
            // A server writing files in one go only (rclone's: "Illegal seek").
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The SFTP server doesn't let a file be written in parts: upload it in one part.",
                inner: error
            );
        }
    }

    public Task CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(() => client.CreateDirectoryAsync(path, cancellationToken));

    public Task RenameAsync(string from, string to, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(() => client.RenameFileAsync(from, to, cancellationToken));

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(() => client.DeleteFileAsync(path, cancellationToken));

    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(() => client.DeleteDirectoryAsync(path, cancellationToken));

    public Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken) =>
        SftpErrors.RunAsync(async () =>
        {
            var attributes = await client.GetAttributesAsync(path, cancellationToken);
            attributes.LastWriteTimeUtc = modified;
            // SSH.NET has no asynchronous way to set them; one small request.
            client.SetAttributes(path, attributes);
        });

    /// <summary>From <c>statvfs@openssh.com</c>, which OpenSSH answers; null from a server without it.</summary>
    public async Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken)
    {
        SftpFileSystemInformation status;
        try
        {
            status = await SftpErrors.RunAsync(() => client.GetStatusAsync(path, cancellationToken));
        }
        catch (RemoteStorageException error) when (error.Kind != RemoteErrorKind.CredentialsEnded)
        {
            return null;
        }
        var unit = status.BlockSize;
        var total = status.TotalBlocks * unit;
        return new RemoteSpace((long)(total - status.FreeBlocks * unit), (long)total);
    }

    public ValueTask DisposeAsync()
    {
        client.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<IReadOnlyList<FileServerEntry>> ReadFolderAsync(
        string folder,
        CancellationToken cancellationToken
    )
    {
        var entries = new List<FileServerEntry>();
        await foreach (var file in client.ListDirectoryAsync(folder, cancellationToken))
        {
            if (file.Name is "." or "..")
                continue;
            var entry = file.IsSymbolicLink ? await FollowAsync(file, cancellationToken) : EntryOf(file);
            if (entry is not null)
                entries.Add(entry);
        }
        return entries;
    }

    /// <summary>What a link points at: a folder when it lists, a file when it opens; null when broken.</summary>
    private async Task<FileServerEntry?> FollowAsync(ISftpFile link, CancellationToken cancellationToken)
    {
        if (await ListsAsync(link.FullName, cancellationToken))
            return new FileServerEntry(link.Name, true, null, link.LastWriteTimeUtc, IsLink: true);
        try
        {
            await using var file = await client.OpenAsync(
                link.FullName,
                FileMode.Open,
                FileAccess.Read,
                cancellationToken
            );
            return new FileServerEntry(link.Name, false, file.Length, link.LastWriteTimeUtc, IsLink: true);
        }
        catch (Exception error) when (SftpErrors.Map(error) is not null)
        {
            return null;
        }
    }

    private async Task<bool> ListsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var items = client
                .ListDirectoryAsync(path, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            await items.MoveNextAsync();
            return true;
        }
        catch (Exception error) when (SftpErrors.Map(error) is not null)
        {
            return false;
        }
    }

    private Task<Stream> OpenAsync(
        string path,
        FileMode mode,
        FileAccess access,
        long offset,
        CancellationToken cancellationToken
    ) =>
        SftpErrors.RunAsync<Stream>(async () =>
        {
            var stream = await client.OpenAsync(path, mode, access, cancellationToken);
            if (offset > 0)
                stream.Seek(offset, SeekOrigin.Begin);
            return new MappedStream(stream, SftpErrors.Map);
        });

    private static FileServerEntry EntryOf(ISftpFile file) =>
        new(file.Name, file.IsDirectory, file.IsDirectory ? null : file.Length, file.LastWriteTimeUtc);
}
