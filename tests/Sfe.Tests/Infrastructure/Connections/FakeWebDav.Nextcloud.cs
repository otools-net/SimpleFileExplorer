using System.Globalization;
using System.Net;
using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// <see cref="FakeWebDav"/> answering as a Nextcloud installed in <c>/cloud/</c> of <c>nas.example</c>: the OCS route
/// <c>cloud/user</c> (login <see cref="FakeWebDav.Name"/>, id <see cref="NextcloudUser"/>: not the login, with a
/// space), the files at <c>remote.php/dav/files/{id}/</c>, <c>oc:fileid</c> (kept by moves, new for copies),
/// <c>oc:permissions</c> (<see cref="Permissions"/> by path), <c>nc:has-preview</c> (pictures), previews at
/// <c>index.php/core/preview</c>, and deletes kept in <see cref="Trashed"/>. As at a real one, its own properties are
/// told only when asked.
/// </summary>
public sealed partial class FakeWebDav
{
    public const string NextcloudServer = "https://nas.example/cloud/";
    public const string NextcloudUser = "Ann K";

    private readonly Dictionary<string, int> _ids = new(StringComparer.Ordinal);
    private int _lastId = 1;

    public FakeWebDav() { }

    private FakeWebDav(string top) => _top = top;

    public bool IsNextcloud { get; private init; }

    /// <summary>
    /// <c>oc:permissions</c> by path; a folder's are otherwise <c>RGDNVCK</c>, a file's <c>RGDNVW</c>.
    /// </summary>
    public Dictionary<string, string> Permissions { get; } = [];

    /// <summary>The paths deleted (into the Nextcloud's trash).</summary>
    public List<string> Trashed { get; } = [];

    /// <summary>Previews are refused (<c>404</c>), as for a type the server makes none of.</summary>
    public bool RefusesPreviews { get; set; }

    /// <summary>A Nextcloud with the account's files folder empty.</summary>
    public static FakeWebDav Nextcloud() => new($"/cloud/remote.php/dav/files/{NextcloudUser}") { IsNextcloud = true };

    /// <summary>The credentials SFE keeps for the fake Nextcloud's account.</summary>
    public static string NextcloudCredentials() =>
        System.Text.Json.JsonSerializer.Serialize(
            new
            {
                address = $"{NextcloudServer}remote.php/dav/files/Ann%20K/",
                name = Name,
                password = Password,
                server = NextcloudServer,
            }
        );

    /// <summary>The <c>oc:fileid</c> of the item at a path (given when first asked).</summary>
    public string IdOf(string path)
    {
        if (!_ids.TryGetValue(path, out var id))
            _ids[path] = id = ++_lastId;
        return id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The answer of a route outside the files (the OCS user, previews); null for the files'.</summary>
    private HttpResponseMessage? NextcloudAnswer(HttpRequestMessage request)
    {
        var address = request.RequestUri!;
        if (address.AbsolutePath == "/cloud/ocs/v2.php/cloud/user")
        {
            var user = System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    ocs = new
                    {
                        data = new Dictionary<string, string> { ["id"] = NextcloudUser, ["display-name"] = "Ann Kay" },
                    },
                }
            );
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(user, Encoding.UTF8, "application/json"),
            };
        }
        if (address.AbsolutePath != "/cloud/index.php/core/preview")
            return null;
        var query = System.Web.HttpUtility.ParseQueryString(address.Query);
        var path = _ids.FirstOrDefault(i => i.Value.ToString(CultureInfo.InvariantCulture) == query["fileId"]).Key;
        if (RefusesPreviews || path is null || !HasPreview(path))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        var preview = new ByteArrayContent(Encoding.UTF8.GetBytes($"preview of {path} at {query["x"]}"));
        preview.Headers.ContentType = new("image/png");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = preview };
    }

    /// <summary>The Nextcloud's own properties of an item, when asked (<c>oc:fileid</c> in the request).</summary>
    private string NextcloudProps(string path, Item item)
    {
        if (!IsNextcloud || !Requests[^1].Body.Contains("oc:fileid", StringComparison.Ordinal))
            return "";
        var permissions = Permissions.GetValueOrDefault(path) ?? (item.IsFolder ? "RGDNVCK" : "RGDNVW");
        var preview = HasPreview(path) ? "true" : "false";
        return $"<oc:fileid xmlns:oc=\"http://owncloud.org/ns\">{IdOf(path)}</oc:fileid>"
            + $"<oc:permissions xmlns:oc=\"http://owncloud.org/ns\">{permissions}</oc:permissions>"
            + $"<nc:has-preview xmlns:nc=\"http://nextcloud.org/ns\">{preview}</nc:has-preview>";
    }

    private bool HasPreview(string path) =>
        _items.GetValueOrDefault(path) is { IsFolder: false }
        && (path.EndsWith(".jpg", StringComparison.Ordinal) || path.EndsWith(".png", StringComparison.Ordinal));
}
