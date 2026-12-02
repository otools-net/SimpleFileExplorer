using System.Text.Json;
using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// What an FTP connection keeps (protected, as every connection's credentials): where the server is, how it is
/// protected, the account's name and password, the server's certificate accepted at the sign-in when this computer
/// doesn't trust it, and the server's folder the connection is on.
/// </summary>
public sealed record FtpCredentials
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The server's name or address.</summary>
    public required string Host { get; init; }

    /// <summary>Its port.</summary>
    public int Port { get; init; } = FtpAddress.DefaultPort;

    /// <summary>How the connection is protected.</summary>
    public FtpSecurity Security { get; init; }

    /// <summary>The account's name.</summary>
    public required string Name { get; init; }

    /// <summary>Its password.</summary>
    public required string Password { get; init; }

    /// <summary>
    /// The server's certificate accepted by the person (<c>SHA256:</c> and its fingerprint in hexadecimal), when this
    /// computer doesn't trust it (one the server made itself): another one is refused before the name and password
    /// are sent. Null when the certificate is trusted as any web site's (or for plain FTP).
    /// </summary>
    public string? Certificate { get; init; }

    /// <summary>The server's folder the connection is on (absolute): the address's, or the account's home.</summary>
    public string? Folder { get; init; }

    /// <summary>The credentials as stored (JSON).</summary>
    public string Write() => JsonSerializer.Serialize(this, Json);

    /// <summary>
    /// Credentials as stored; a text that isn't throws a <see cref="RemoteStorageException"/>: the connection has to
    /// sign in again.
    /// </summary>
    public static FtpCredentials Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize<FtpCredentials>(text, Json) is { Host.Length: > 0 } credentials)
                return credentials;
        }
        catch (JsonException) { }
        throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The connection's sign-in can't be read.");
    }
}
