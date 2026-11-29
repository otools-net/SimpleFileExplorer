using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Connections.WebDav;

namespace Otools.Net.Sfe.Core.Connections.Nextcloud;

/// <summary>
/// Who signs in to a Nextcloud, and where their files are: the server's address from what was typed (any of its
/// pages' addresses), the account's id and name from its OCS route <c>cloud/user</c> (a login name may be an email,
/// the files' WebDAV address names the id), then <c>remote.php/dav/files/{id}/</c>.
/// </summary>
internal static partial class NextcloudAccount
{
    /// <summary>
    /// The server's address (https, ending in <c>/</c>, with the folder Nextcloud is installed in) from one of its
    /// addresses: the page of its files as the browser shows it (query and fragment dropped), its WebDAV address;
    /// null when it is not an address SFE calls (https, no name or password in it).
    /// </summary>
    public static Uri? ServerOf(string? typed)
    {
        if (!Uri.TryCreate(typed?.Trim(), UriKind.Absolute, out var address))
            return null;
        if (address.Scheme != Uri.UriSchemeHttps || address.UserInfo.Length > 0 || address.Host.Length == 0)
            return null;
        var path = address.AbsolutePath;
        if (NextcloudPage().Match(path) is { Success: true } page)
            path = path[..page.Index];
        return new Uri(address, path.EndsWith('/') ? path : path + "/");
    }

    /// <summary>The address of the account's files (from <see cref="ServerOf"/>).</summary>
    public static Uri FilesOf(Uri server, string id) =>
        new(server, $"remote.php/dav/files/{Uri.EscapeDataString(id)}/");

    /// <summary>
    /// The account the name and password open: its id and the name it shows; <see cref="RemoteErrorKind.Refused"/>
    /// saying what is wrong otherwise.
    /// </summary>
    public static async Task<(string Id, string Shown)> UserAsync(
        WebDavApi api,
        Uri server,
        CancellationToken cancellationToken
    )
    {
        using var response = await api.SendAsync(
            HttpMethod.Get,
            new Uri(server, "ocs/v2.php/cloud/user?format=json"),
            request =>
            {
                request.Headers.Add("OCS-APIRequest", "true");
                request.Headers.Accept.ParseAdd("application/json");
            },
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The server refused the name or password (with two-step sign-in, use an app password)."
            );
        }
        if (response.StatusCode != HttpStatusCode.OK)
            throw NotNextcloud();
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var answer = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
            return UserOf(answer.RootElement.GetProperty("ocs").GetProperty("data"));
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw NotNextcloud();
        }
    }

    private static (string Id, string Shown) UserOf(JsonElement data)
    {
        var id = data.GetProperty("id").GetString();
        if (string.IsNullOrEmpty(id))
            throw NotNextcloud();
        var shown = data.TryGetProperty("display-name", out var name) ? name.GetString() : null;
        return (id, string.IsNullOrWhiteSpace(shown) ? id : shown);
    }

    private static RemoteStorageException NotNextcloud() =>
        new(RemoteErrorKind.Refused, "No Nextcloud answered at that address.");

    /// <summary>Where Nextcloud's own paths start in an address: what comes before is the server's.</summary>
    [GeneratedRegex(@"/(index\.php|remote\.php|public\.php|ocs|apps|login|settings)(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex NextcloudPage();
}
