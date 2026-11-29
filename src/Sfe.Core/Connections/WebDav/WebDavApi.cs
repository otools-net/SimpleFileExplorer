using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// The requests SFE sends to a WebDAV server (RFC 4918), with the connection's name and password (HTTP Basic) and
/// paths from the connection's address. A redirect is followed once, only to the same address ending in <c>/</c>
/// (servers send a folder asked without it there); every other one is a failure, never followed.
/// </summary>
internal sealed class WebDavApi(HttpClient http, WebDavCredentials credentials)
{
    /// <summary>The properties a listing asks for.</summary>
    private const string ItemProps = "<d:resourcetype/><d:getcontentlength/><d:getlastmodified/>";

    /// <summary>
    /// What a Nextcloud tells besides: the item's id, what may be done with it, whether it has a preview.
    /// </summary>
    private const string NextcloudProps = "<oc:fileid/><oc:permissions/><nc:has-preview/>";

    private const string Namespaces =
        "xmlns:d=\"DAV:\" xmlns:oc=\"http://owncloud.org/ns\" xmlns:nc=\"http://nextcloud.org/ns\"";

    private const string QuotaProps = "<d:quota-used-bytes/><d:quota-available-bytes/>";

    private static readonly HttpMethod PropFind = new("PROPFIND");

    private readonly AuthenticationHeaderValue _authorization = new(
        "Basic",
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credentials.Name}:{credentials.Password}"))
    );

    public Uri Base { get; } = credentials.Base;

    /// <summary>
    /// The address of <paramref name="path"/> (from <see cref="Base"/>), a folder's ending in <c>/</c>.
    /// </summary>
    public Uri AddressOf(string path, bool folder = false)
    {
        if (path.Length == 0)
            return Base;
        var escaped = string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
        return new Uri(Base, folder ? escaped + "/" : escaped);
    }

    /// <summary>
    /// The item at <paramref name="path"/> (<paramref name="depth"/> 0) or a folder with its items (1); null when
    /// nothing is there.
    /// </summary>
    public async Task<List<WebDavEntry>?> PropFindAsync(
        string path,
        int depth,
        CancellationToken cancellationToken,
        bool quota = false
    )
    {
        var props =
            quota ? QuotaProps
            : credentials.IsNextcloud ? ItemProps + NextcloudProps
            : ItemProps;
        var body =
            $"""<?xml version="1.0" encoding="utf-8"?><d:propfind {Namespaces}><d:prop>{props}</d:prop>"""
            + "</d:propfind>";
        using var response = await SendAsync(
            PropFind,
            AddressOf(path),
            request =>
            {
                request.Headers.Add("Depth", depth.ToString(System.Globalization.CultureInfo.InvariantCulture));
                request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
            },
            cancellationToken
        );
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            return null;
        if (response.StatusCode != HttpStatusCode.MultiStatus)
            throw WebDavErrors.FromAnswer(response);
        try
        {
            await using var answer = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await WebDavMultiStatus.ReadAsync(answer, Base, cancellationToken);
        }
        catch (Exception error) when (WebDavErrors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }

    /// <summary>
    /// Sends a request made by <paramref name="fill"/> to <paramref name="address"/>, signed in; the answer whatever
    /// its status (the caller reads it), its headers read only.
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        Uri address,
        Action<HttpRequestMessage> fill,
        CancellationToken cancellationToken
    )
    {
        var response = await SendOnceAsync(method, address, fill, cancellationToken);
        if (FolderAddress(response, address) is not { } folder)
            return response;
        response.Dispose();
        return await SendOnceAsync(method, folder, fill, cancellationToken);
    }

    /// <summary>The address ending in <c>/</c> a redirect names; null for any other answer.</summary>
    private static Uri? FolderAddress(HttpResponseMessage response, Uri address)
    {
        if ((int)response.StatusCode is not (301 or 302 or 307 or 308) || response.Headers.Location is not { } to)
            return null;
        var target = to.IsAbsoluteUri ? to : new Uri(address, to);
        var folder = new Uri(address.AbsoluteUri + "/");
        // Compared decoded: Apache writes its escapes in lower case (%c3%a9). Sent again as SFE spells it.
        var same =
            Uri.Compare(target, folder, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.Ordinal)
                == 0
            && Uri.UnescapeDataString(target.AbsolutePath) == Uri.UnescapeDataString(folder.AbsolutePath);
        return same ? folder : null;
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        HttpMethod method,
        Uri address,
        Action<HttpRequestMessage> fill,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Authorization = _authorization;
        fill(request);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception error)
            when (!cancellationToken.IsCancellationRequested && WebDavErrors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }
}
