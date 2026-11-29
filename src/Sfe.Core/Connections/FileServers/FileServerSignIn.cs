namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>What a file server's sign-in checks once connected, whatever its protocol (SFTP, FTP).</summary>
public static class FileServerSignIn
{
    /// <summary>
    /// The folder the connection is on: the one typed in the address (<paramref name="typed"/>), which must be a
    /// folder there, or the account's home; <see cref="RemoteErrorKind.Refused"/> saying what is wrong.
    /// </summary>
    public static async Task<string> FolderAsync(
        IFileServerSession session,
        string? typed,
        CancellationToken cancellationToken
    )
    {
        if (typed is null)
            return session.Home;
        return await session.GetAsync(typed, cancellationToken) switch
        {
            null => throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The server has no folder at that address."
            ),
            { IsFolder: false } => throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "That address is a file's, not a folder's."
            ),
            _ => typed,
        };
    }
}
