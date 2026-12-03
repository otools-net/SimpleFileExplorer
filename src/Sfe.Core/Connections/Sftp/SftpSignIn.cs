using Otools.Net.Sfe.Core.Connections.SignIns;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// What an SFTP sign-in checks: the form's fields read into <see cref="SftpCredentials"/> before any call, and the
/// folder checked by FileServerSignIn once signed in.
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

    private static string PasswordOf(IReadOnlyDictionary<string, string> fields) =>
        fields.GetValueOrDefault("password") is { Length: > 0 } password
            ? password
            : throw Refused("Type the password.");

    private static string KeyOf(IReadOnlyDictionary<string, string> fields) =>
        SftpKeys.Normalize(fields.GetValueOrDefault("key"))
        ?? throw Refused("Paste all of the private key, from -----BEGIN to its -----END line.");

    private static RemoteStorageException Refused(string message) => new(RemoteErrorKind.Refused, message);
}
