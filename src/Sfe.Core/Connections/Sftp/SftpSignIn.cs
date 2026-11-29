using Otools.Net.Sfe.Core.Connections.FileServers;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// What an SFTP sign-in checks: the form's fields read into <see cref="SftpCredentials"/> before any call, and the
/// connection's folder found once signed in.
/// </summary>
internal static class SftpSignIn
{
    public const string RefusedProblem = "The server refused the name, password or key.";

    /// <summary>The fields typed; <see cref="RemoteErrorKind.Refused"/> saying which is wrong.</summary>
    public static SftpCredentials CredentialsOf(SignInStart start)
    {
        if (start.Kind is not (SignInKind.Password or SignInKind.Key))
            throw Refused("SFTP signs in with a password or a private key.");
        var fields = start.Fields;
        var address = SftpAddress.Parse(fields.GetValueOrDefault("address"))
            ?? throw Refused("Type the server's name or address, such as nas.example.org or nas.example.org:2222.");
        var name = fields.GetValueOrDefault("name")?.Trim() ?? "";
        if (name.Length == 0)
            throw Refused("Type the user name.");
        return new SftpCredentials
        {
            Host = address.Host,
            Port = address.Port,
            Name = name,
            Password = start.Kind == SignInKind.Password ? PasswordOf(fields) : null,
            Key = start.Kind == SignInKind.Key ? KeyOf(fields) : null,
            Passphrase = start.Kind == SignInKind.Key ? fields.GetValueOrDefault("passphrase") : null,
            HostKey = SftpHostKeys.Normalize(fields.GetValueOrDefault("hostKey")),
            Folder = address.Folder,
        };
    }

    /// <summary>
    /// The folder the connection is on: the address's, which must be a folder there, or the account's home.
    /// </summary>
    public static async Task<string> FolderAsync(
        IFileServerSession session,
        SftpCredentials credentials,
        CancellationToken cancellationToken
    )
    {
        if (credentials.Folder is not { } folder)
            return session.Home;
        return await session.GetAsync(folder, cancellationToken) switch
        {
            null => throw Refused("The server has no folder at that address."),
            { IsFolder: false } => throw Refused("That address is a file's, not a folder's."),
            _ => folder,
        };
    }

    private static string PasswordOf(IReadOnlyDictionary<string, string> fields) =>
        fields.GetValueOrDefault("password") is { Length: > 0 } password
            ? password
            : throw Refused("Type the password.");

    private static string KeyOf(IReadOnlyDictionary<string, string> fields) =>
        SftpKeys.Normalize(fields.GetValueOrDefault("key"))
        ?? throw Refused("Paste all of the private key, from -----BEGIN to its -----END line.");

    private static RemoteStorageException Refused(string message) => new(RemoteErrorKind.Refused, message);
}
