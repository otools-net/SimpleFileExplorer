using System.Text.Json;
using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// What an SFTP connection keeps (protected, as every connection's credentials): where the server is, the account's
/// name and its password or private key, the server's key accepted at the sign-in, and the server's folder the
/// connection is on.
/// </summary>
public sealed record SftpCredentials
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The server's name or address.</summary>
    public required string Host { get; init; }

    /// <summary>Its port.</summary>
    public int Port { get; init; } = SftpAddress.DefaultPort;

    /// <summary>The account's name.</summary>
    public required string Name { get; init; }

    /// <summary>Null when signing in with a key.</summary>
    public string? Password { get; init; }

    /// <summary>The private key's text (OpenSSH or PEM, lines restored by <see cref="SftpKeys"/>).</summary>
    public string? Key { get; init; }

    /// <summary>The private key's passphrase, when it has one.</summary>
    public string? Passphrase { get; init; }

    /// <summary>
    /// The server's key accepted, as its SHA-256 fingerprint (<c>SHA256:…</c>): a server showing another is refused
    /// before anything is sent to it. Null only while signing in, before the person has checked it.
    /// </summary>
    public string? HostKey { get; init; }

    /// <summary>The server's folder the connection is on (absolute): the address's, or the account's home.</summary>
    public string? Folder { get; init; }

    /// <summary>The credentials as stored (JSON).</summary>
    public string Write() => JsonSerializer.Serialize(this, Json);

    /// <summary>
    /// Credentials as stored; a text that isn't throws a <see cref="RemoteStorageException"/>: the connection has to
    /// sign in again.
    /// </summary>
    public static SftpCredentials Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize<SftpCredentials>(text, Json) is { Host.Length: > 0 } credentials)
                return credentials;
        }
        catch (JsonException) { }
        throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The connection's sign-in can't be read.");
    }
}
