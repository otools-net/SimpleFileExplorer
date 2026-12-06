using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>What the tests of the network drive's locks share: a LOCK, its token, an UNLOCK.</summary>
public abstract class DavLockTestBase : DavWriteTestBase
{
    /// <summary>A LOCK body (RFC 4918, §9.10.7's example) of <paramref name="scope"/> with an owner.</summary>
    protected static string LockBody(string scope = "exclusive", string owner = "<D:href>tester</D:href>") =>
        "<?xml version=\"1.0\" encoding=\"utf-8\" ?><D:lockinfo xmlns:D=\"DAV:\"><D:lockscope><D:"
        + scope
        + "/></D:lockscope><D:locktype><D:write/></D:locktype><D:owner>"
        + owner
        + "</D:owner></D:lockinfo>";

    /// <summary>A LOCK of <paramref name="url"/>, with headers.</summary>
    protected Task<HttpResponseMessage> LockAsync(
        HttpClient client,
        string url,
        string? body = null,
        params (string Name, string Value)[] headers
    ) =>
        SendAsync(
            client,
            "LOCK",
            url,
            new StringContent(body ?? LockBody(), Encoding.UTF8, "application/xml"),
            headers
        );

    /// <summary>A LOCK that must be taken (200 or 201): its token, without brackets.</summary>
    protected async Task<string> LockedAsync(
        HttpClient client,
        string url,
        string? body = null,
        params (string Name, string Value)[] headers
    )
    {
        var response = await LockAsync(client, url, body, headers);
        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.IsTrue(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"{response.StatusCode}: {text}"
        );
        var header = response.Headers.GetValues("Lock-Token").Single();
        Assert.AreEqual(header.Trim('<', '>'), TokenIn(XDocument.Parse(text)));
        return header.Trim('<', '>');
    }

    /// <summary>The token of the only <c>activelock</c> of a document.</summary>
    protected static string TokenIn(XDocument document) =>
        document.Descendants(D + "activelock").Single().Element(D + "locktoken")!.Element(D + "href")!.Value;

    /// <summary>An UNLOCK of <paramref name="token"/> at <paramref name="url"/>.</summary>
    protected Task<HttpResponseMessage> UnlockAsync(HttpClient client, string url, string token) =>
        SendAsync(client, "UNLOCK", url, null, ("Lock-Token", $"<{token}>"));

    /// <summary>The <c>If</c> header naming <paramref name="token"/> for the request's own address.</summary>
    protected static (string, string) If(string token) => ("If", $"(<{token}>)");
}
