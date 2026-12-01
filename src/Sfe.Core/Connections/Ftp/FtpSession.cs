using FluentFTP;
using Otools.Net.Sfe.Core.Connections.FileServers;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// An FTP session over FluentFTP's <see cref="AsyncFtpClient"/>, connected and signed in by <see cref="FtpConnector"/>:
/// one command at a time. Items are asked with <c>MLST</c> when the server has it, else a folder is found by changing
/// into it and a file by its size (<c>SIZE</c>, <c>MDTM</c>): never a listing of the folder holding them. A link is
/// shown as what it points at and deleted as a link. A failure leaving the connection out of step (a timeout, a
/// read stopped early) closes the session (<see cref="IsOpen"/> false), so the pool drops it.
/// </summary>
internal sealed class FtpSession(AsyncFtpClient client, string home) : IFileServerSession
{
    private bool _broken;

    public string Home { get; } = home;

    public bool IsOpen => !_broken && client.IsConnected;

    public Task<IReadOnlyList<FileServerEntry>> ListAsync(string folder, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var entries = new List<FileServerEntry>();
            foreach (var item in await client.GetListing(folder, cancellationToken))
            {
                if (item.Name is "." or ".." || item.Name.Length == 0)
                    continue;
                var entry =
                    item.Type == FtpObjectType.Link
                        ? await FollowAsync(item.FullName, item.Name, cancellationToken)
                        : EntryOf(item);
                if (entry is not null)
                    entries.Add(entry);
            }
            return (IReadOnlyList<FileServerEntry>)entries;
        });

    public Task<FileServerEntry?> GetAsync(string path, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            if (path == "/")
                return new FileServerEntry("", true);
            var name = path[(path.LastIndexOf('/') + 1)..];
            if (!client.HasFeature(FtpCapability.MLST))
                return await AskAsync(path, name, cancellationToken);
            return await client.GetObjectInfo(path, false, cancellationToken) switch
            {
                null => null,
                { Type: FtpObjectType.Link } => await FollowAsync(path, name, cancellationToken),
                var item => EntryOf(item) with { Name = name },
            };
        });

    public Task<Stream> OpenReadAsync(string path, long offset, CancellationToken cancellationToken) =>
        RunAsync<Stream>(async () =>
        {
            var data = await client.OpenRead(path, FtpDataType.Binary, offset, false, cancellationToken);
            return new MappedStream(new FtpTransferStream(data, this, reading: true), FtpErrors.Map);
        });

    /// <summary>From the start, <c>STOR</c>; further on, <c>APPE</c> (the storage checked the file's length).</summary>
    public Task<Stream> OpenWriteAsync(string path, long offset, CancellationToken cancellationToken) =>
        RunAsync<Stream>(async () =>
        {
            var data =
                offset == 0
                    ? await client.OpenWrite(path, FtpDataType.Binary, -1, cancellationToken)
                    : await client.OpenAppend(path, FtpDataType.Binary, offset, cancellationToken);
            return new MappedStream(new FtpTransferStream(data, this, reading: false), FtpErrors.Map);
        });

    public Task CreateFolderAsync(string path, CancellationToken cancellationToken) =>
        CommandAsync("MKD", path, cancellationToken);

    public Task RenameAsync(string from, string to, CancellationToken cancellationToken) =>
        RunAsync(() => client.Rename(from, to, cancellationToken));

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        CommandAsync("DELE", path, cancellationToken);

    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken) =>
        CommandAsync("RMD", path, cancellationToken);

    /// <summary>
    /// <c>MFMT</c>, else <c>MDTM</c> with a date (vsftpd); <see cref="RemoteErrorKind.NotSupported"/> from a server
    /// with neither. A server refusing it says nothing (FluentFTP drops the reply): the upload keeps its own date.
    /// </summary>
    public Task SetModifiedAsync(string path, DateTime modified, CancellationToken cancellationToken)
    {
        if (!client.HasFeature(FtpCapability.MFMT) && !client.HasFeature(FtpCapability.MDTM))
            throw new RemoteStorageException(RemoteErrorKind.NotSupported, "The FTP server can't set dates.");
        var utc = DateTime.SpecifyKind(modified, DateTimeKind.Utc);
        return RunAsync(() => client.SetModifiedTime(path, utc, cancellationToken));
    }

    /// <summary>FTP has no standard way to tell the space used.</summary>
    public Task<RemoteSpace?> SpaceAsync(string path, CancellationToken cancellationToken) =>
        Task.FromResult<RemoteSpace?>(null);

    public async ValueTask DisposeAsync()
    {
        _broken = true;
        try
        {
            await client.DisposeAsync();
        }
        catch (Exception error) when (FtpErrors.Map(error) is not null)
        {
            // Closing a connection already lost.
        }
    }

    /// <summary>The connection is out of step (a transfer stopped early, a reply missed): no further command.</summary>
    internal void Break() => _broken = true;

    /// <summary>Without <c>MLST</c>: a folder when the server changes into it, else a file when it tells a size.
    /// </summary>
    private async Task<FileServerEntry?> AskAsync(string path, string name, CancellationToken cancellationToken)
    {
        if (await FolderAsync(path, cancellationToken) is { } folder)
            return folder with { Name = name };
        var size = await client.GetFileSize(path, -1, cancellationToken);
        if (size < 0)
            return null;
        var modified = await client.GetModifiedTime(path, cancellationToken);
        return new FileServerEntry(name, false, size, Utc(modified));
    }

    /// <summary>
    /// A folder when the server changes into it: a link when it says it is elsewhere then (it resolves links), so
    /// that a link to a folder is deleted as a link, never what is in it. Back to the home after.
    /// </summary>
    private async Task<FileServerEntry?> FolderAsync(string path, CancellationToken cancellationToken)
    {
        if (!(await client.Execute("CWD " + Checked(path), cancellationToken)).Success)
            return null;
        var where = await client.Execute("PWD", cancellationToken);
        await client.Execute("CWD " + Checked(Home), cancellationToken);
        var isLink = Quoted(where.Message) is { } now && now.TrimEnd('/') != path.TrimEnd('/');
        return new FileServerEntry("", true, IsLink: isLink);
    }

    /// <summary>What a link points at: a folder when the server changes into it, a file when it tells a size;
    /// null when broken.</summary>
    private async Task<FileServerEntry?> FollowAsync(string path, string name, CancellationToken cancellationToken)
    {
        if ((await client.Execute("CWD " + Checked(path), cancellationToken)).Success)
        {
            await client.Execute("CWD " + Checked(Home), cancellationToken);
            return new FileServerEntry(name, true, IsLink: true);
        }
        var size = await client.GetFileSize(path, -1, cancellationToken);
        return size < 0 ? null : new FileServerEntry(name, false, size, IsLink: true);
    }

    private Task CommandAsync(string verb, string path, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var reply = await client.Execute($"{verb} {Checked(path)}", cancellationToken);
            if (!reply.Success)
                throw FtpErrors.OfReply(reply);
        });

    private Task RunAsync(Func<Task> call) =>
        RunAsync(async () =>
        {
            await call();
            return true;
        });

    /// <summary>One call, its failures mapped; the session no longer used after a lost or stuck connection.</summary>
    private async Task<T> RunAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await FtpErrors.RunAsync(call);
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.Unavailable)
        {
            _broken = true;
            throw;
        }
    }

    /// <summary>A path sent in a command: a line break in it would end the command there.</summary>
    private static string Checked(string path) =>
        path.AsSpan().IndexOfAny('\r', '\n', '\0') < 0
            ? path
            : throw new RemoteStorageException(RemoteErrorKind.Refused, "That name can't be sent to an FTP server.");

    /// <summary>The folder a <c>257 "/path" …</c> reply names (doubled quotes are one).</summary>
    internal static string? Quoted(string? reply)
    {
        var start = reply?.IndexOf('"') ?? -1;
        var end = reply?.LastIndexOf('"') ?? -1;
        return start >= 0 && end > start
            ? reply![(start + 1)..end].Replace("\"\"", "\"", StringComparison.Ordinal)
            : null;
    }

    private static FileServerEntry EntryOf(FtpListItem item)
    {
        var isFolder = item.Type == FtpObjectType.Directory;
        long? length = isFolder || item.Size < 0 ? null : item.Size;
        return new FileServerEntry(item.Name, isFolder, length, Utc(item.Modified));
    }

    private static DateTime? Utc(DateTime date) =>
        date == DateTime.MinValue ? null : DateTime.SpecifyKind(date, DateTimeKind.Utc);
}
