using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// GET and HEAD through the network drive (agents/docs/features/webdav-server.md, §3): ranges, ETags, the library
/// files' protections, the download right; OPTIONS in a space and at the server's root; Office's probes; methods the
/// drive doesn't take yet.
/// </summary>
[TestClass]
public sealed class DavFileTests : DavTestBase
{
    [TestMethod]
    public async Task AFileIsReadWholeInRangesAndOnlyWhenChangedByItsETag()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var bytes = await File.ReadAllBytesAsync(Library.FullPath("RFile2"), Token);

        using var whole = await drive.GetAsync(world.At("RFile2"), Token);
        var etag = whole.Headers.ETag!;
        using var ranged = new HttpRequestMessage(HttpMethod.Get, world.At("RFile2"));
        ranged.Headers.Range = new RangeHeaderValue(10, 19);
        using var part = await drive.SendAsync(ranged, Token);
        using var unchanged = new HttpRequestMessage(HttpMethod.Get, world.At("RFile2"));
        unchanged.Headers.IfNoneMatch.Add(etag);
        using var notModified = await drive.SendAsync(unchanged, Token);
        using var head = await drive.SendAsync(new HttpRequestMessage(HttpMethod.Head, world.At("RFile2")), Token);

        Assert.AreEqual(HttpStatusCode.OK, whole.StatusCode);
        CollectionAssert.AreEqual(bytes, await whole.Content.ReadAsByteArrayAsync(Token));
        Assert.IsFalse(etag.IsWeak);
        Assert.AreEqual(HttpStatusCode.PartialContent, part.StatusCode);
        CollectionAssert.AreEqual(bytes[10..20], await part.Content.ReadAsByteArrayAsync(Token));
        Assert.AreEqual(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, head.StatusCode);
        Assert.AreEqual(bytes.Length, head.Content.Headers.ContentLength);
        Assert.IsEmpty(await head.Content.ReadAsByteArrayAsync(Token));
        Assert.AreEqual("bytes", whole.Headers.AcceptRanges.Single());
    }

    [TestMethod]
    public async Task AFileOpenedInABrowserNeverRunsAsTheAppAndPicturesMayBeKept()
    {
        var world = await WorldAsync(Factory());
        Library.AddFile("page.html", 40);
        var drive = Drive(world);

        using var page = await drive.GetAsync(world.At("page.html"), Token);
        using var photo = await drive.GetAsync(world.At("Media/photo.jpg"), Token);

        Assert.AreEqual("attachment", page.Content.Headers.ContentDisposition?.DispositionType);
        StringAssert.Contains(page.Headers.GetValues("Content-Security-Policy").Single(), "sandbox");
        Assert.AreEqual("nosniff", page.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.AreEqual("same-origin", page.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
        Assert.IsNull(photo.Content.Headers.ContentDisposition);
        Assert.IsFalse(photo.Headers.CacheControl?.NoStore ?? false, "Clients keep pictures by their ETag");
        Assert.IsTrue(photo.Headers.CacheControl?.Private ?? false, "Never a shared cache");
    }

    [TestMethod]
    public async Task ReadingAFileNeedsTheDownloadRightAndAFolderAnswersASentence()
    {
        var world = await WorldAsync(Factory());
        var (carolAccount, _, _) = await UserWithDriveAsync(world, "carol");
        var viewer = await TokenClients.CreateAsync(
            world.Factory,
            carolAccount.Id,
            new("Viewer", Rights: [Rights.Browse, Rights.ViewFiles, Rights.WebDav]),
            Token
        );
        var carol = Drive(world.Factory, "carol", viewer.Secret);

        using var listed = await PropfindAsync(carol, world.At(), "1");
        using var refused = await carol.GetAsync(world.At("RFile1.txt"), Token);
        using var folder = await Drive(world).GetAsync(world.At("ChildDir/"), Token);

        Assert.AreEqual((HttpStatusCode)207, listed.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, folder.StatusCode);
        StringAssert.Contains(await folder.Content.ReadAsStringAsync(Token), "This is a folder");
    }

    [TestMethod]
    public async Task OptionsTellsWebDavInASpaceAndAtTheServersRoot()
    {
        var world = await WorldAsync(Factory());
        var visitor = Keep(world.Factory.CreateClient());

        using var inSpace = await Drive(world).SendAsync(new HttpRequestMessage(HttpMethod.Options, world.At()), Token);
        using var root = await visitor.SendAsync(new HttpRequestMessage(HttpMethod.Options, "/"), Token);
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/");
        preflight.Headers.Add("Access-Control-Request-Method", "PUT");
        preflight.Headers.Add("Origin", "https://elsewhere.example");
        using var crossSite = await visitor.SendAsync(preflight, Token);
        using var probe = await visitor.GetAsync("/_vti_bin/owssvr.dll", Token);
        using var probePage = await visitor.GetAsync("/_vti_inf.html", Token);
        using var unsigned = await visitor.SendAsync(new HttpRequestMessage(HttpMethod.Options, world.At()), Token);

        Assert.AreEqual(HttpStatusCode.OK, inSpace.StatusCode);
        Assert.AreEqual("1, 2", inSpace.Headers.GetValues("DAV").Single());
        Assert.AreEqual("DAV", inSpace.Headers.GetValues("MS-Author-Via").Single());
        StringAssert.Contains(string.Join(",", inSpace.Content.Headers.Allow), "PROPFIND");
        Assert.AreEqual(HttpStatusCode.OK, root.StatusCode);
        Assert.AreEqual("1, 2", root.Headers.GetValues("DAV").Single());
        Assert.IsFalse(crossSite.Headers.Contains("DAV"), "A browser's pre-flight is not a WebDAV client");
        Assert.AreEqual(HttpStatusCode.NotFound, probe.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, probePage.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, unsigned.StatusCode);
    }

    [TestMethod]
    public async Task WithoutWebDavTheServersRootSaysNothingOfIt()
    {
        var factory = ApiClients.CreateFactory(Library);
        Keep(factory);
        await WorldAsync(factory);

        using var root = await Keep(factory.CreateClient())
            .SendAsync(new HttpRequestMessage(HttpMethod.Options, "/"), Token);

        Assert.IsFalse(root.Headers.Contains("DAV"));
    }

    [TestMethod]
    public async Task TheExposureCheckNamesTheSpacesOpenAsANetworkDrive()
    {
        var world = await WorldAsync(Factory());

        var report = await world.Admin.GetFromJsonAsync<JsonObject>($"{V1}/system/exposure", Token);

        var ids = report!["items"]!.AsArray().Select(item => item!["id"]!.GetValue<string>()).ToList();
        CollectionAssert.Contains(ids, "webdav-on");
        CollectionAssert.Contains(ids, "webdav-without-https");
    }

    [TestMethod]
    public async Task MethodsTheDriveDoesntTakeAreRefusedWithTheMethodsItTakes()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        using var post = await drive.PostAsync(world.At(), new StringContent("x"), Token);
        using var options = await drive.SendAsync(new HttpRequestMessage(HttpMethod.Options, world.At()), Token);

        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        foreach (
            var method in new[] { "PROPFIND", "PROPPATCH", "PUT", "DELETE", "MKCOL", "COPY", "MOVE", "LOCK", "UNLOCK" }
        )
        {
            CollectionAssert.Contains(post.Content.Headers.Allow.ToList(), method);
            CollectionAssert.Contains(options.Content.Headers.Allow.ToList(), method);
        }
        Assert.AreEqual("1, 2", options.Headers.GetValues("DAV").Single());
    }
}
