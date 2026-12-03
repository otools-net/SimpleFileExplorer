using Otools.Net.Sfe.Core.Connections.SignIns;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// What an FTP sign-in checks: the form's fields read into <see cref="FtpCredentials"/> before any call, and the
/// folder checked by FileServerSignIn once signed in.
/// </summary>
internal static class FtpSignIn
{
    public const string RefusedProblem = "The server refused the name or password.";

    /// <summary>The fields typed; <see cref="RemoteErrorKind.Refused"/> saying which is wrong.</summary>
    public static FtpCredentials CredentialsOf(SignInStart start)
    {
        if (start.Kind != SignInKind.Password)
            throw Refused("FTP signs in with a name and password.");
        var fields = start.Fields;
        var address = FtpAddress.Parse(fields.GetValueOrDefault("address"))
            ?? throw Refused("Type the server's name or address, such as nas.example.org or nas.example.org:2121.");
        var name = fields.GetValueOrDefault("name")?.Trim() ?? "";
        if (name.Length == 0)
            throw Refused("Type the user name.");
        if (fields.GetValueOrDefault("password") is not { Length: > 0 } password)
            throw Refused("Type the password.");
        var plain = IsTicked(fields.GetValueOrDefault("plain"));
        if (plain && address.Implicit)
            throw Refused("An ftps:// address is always secure: untick “Plain FTP”, or type the address without it.");
        return new FtpCredentials
        {
            Host = address.Host,
            Port = address.Port,
            Security =
                plain ? FtpSecurity.Plain
                : address.Implicit ? FtpSecurity.Implicit
                : FtpSecurity.Explicit,
            Name = name,
            Password = password,
            Certificate = plain ? null : FtpCertificates.Normalize(fields.GetValueOrDefault("certificate")),
            Folder = address.Folder,
        };
    }

    /// <summary>A ticked box sends <c>true</c>.</summary>
    private static bool IsTicked(string? value) =>
        value is not null && (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "on");

    private static RemoteStorageException Refused(string message) => new(RemoteErrorKind.Refused, message);
}
