using System.Text.Json;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// What a WebDAV connection keeps (protected, as every connection's credentials): the folder's address as typed and
/// checked (<see cref="AddressOf"/>), the name and the password. Sent as HTTP Basic authentication, over https only.
/// </summary>
/// <param name="Address">The folder's WebDAV address, as typed and checked.</param>
/// <param name="Name">The account's name.</param>
/// <param name="Password">Its password (an app password on Nextcloud).</param>
/// <param name="Server">A Nextcloud connection's server address (ending in <c>/</c>: its previews are there), the
/// folder's being its WebDAV address; null for a plain WebDAV server.</param>
internal sealed record WebDavCredentials(string Address, string Name, string Password, string? Server = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The server is a Nextcloud: its own properties are asked (ids, permissions, previews).</summary>
    public bool IsNextcloud => Server is not null;

    /// <summary>The address as a folder's: ending in <c>/</c>, so the paths below it are added to it.</summary>
    public Uri Base => new(Address.EndsWith('/') ? Address : Address + "/");

    public string Write() => JsonSerializer.Serialize(this, Json);

    public static WebDavCredentials Read(string text)
    {
        try
        {
            if (JsonSerializer.Deserialize<WebDavCredentials>(text, Json) is { Address.Length: > 0 } credentials)
                return credentials;
        }
        catch (JsonException) { }
        throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The connection's sign-in can't be read.");
    }

    /// <summary>
    /// The address typed, as SFE calls it: absolute, https, no name or password in it, no query or fragment; null
    /// when it isn't one.
    /// </summary>
    public static Uri? AddressOf(string? typed)
    {
        if (!Uri.TryCreate(typed?.Trim(), UriKind.Absolute, out var address))
            return null;
        if (address.Scheme != Uri.UriSchemeHttps || address.UserInfo.Length > 0 || address.Host.Length == 0)
            return null;
        return address.Query.Length > 0 || address.Fragment.Length > 0 ? null : address;
    }
}
