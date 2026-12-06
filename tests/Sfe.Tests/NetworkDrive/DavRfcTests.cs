using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The status of each case RFC 4918 names for the methods that write (written from the RFC, sections 9.2 to 9.9, and
/// its section 10 on headers), and the checks of a MOVE or COPY's destination
/// (agents/docs/features/webdav-server-security.md, "Destination pointing elsewhere").
/// </summary>
[TestClass]
public sealed class DavRfcTests : DavWriteTestBase
{
    private const string Win = "urn:schemas-microsoft-com:";

    [TestMethod]
    public async Task MkcolAnswersAsTheRfcSays()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        // §9.3.1: 405 when something is there, 409 without the folder above, 415 with a body it doesn't know.
        using var overFile = await SendAsync(drive, "MKCOL", world.At("RFile2"));
        using var overFolder = await SendAsync(drive, "MKCOL", world.At("ChildDir"));
        using var noParent = await SendAsync(drive, "MKCOL", world.At("Nowhere/New"));
        using var body = await SendAsync(drive, "MKCOL", world.At("WithBody"), new StringContent("<x/>"));
        using var top = await SendAsync(drive, "MKCOL", world.At());
        using var made = await SendAsync(drive, "MKCOL", world.At("Made/"));

        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, overFile.StatusCode);
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, overFolder.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, noParent.StatusCode);
        Assert.AreEqual(HttpStatusCode.UnsupportedMediaType, body.StatusCode);
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, top.StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, made.StatusCode);
        Assert.IsFalse(Directory.Exists(Library.FullPath("WithBody")));
    }

    [TestMethod]
    public async Task CopyAndMoveAnswerAsTheRfcSays()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        HttpStatusCode[] statuses =
        [
            // §9.8.5 and §9.9.4: onto itself 403; Overwrite F onto an item 412; no folder above the destination 409.
            (await TransferAsync(drive, world, "COPY", "RFile2", "RFile2")).StatusCode,
            (await TransferAsync(drive, world, "MOVE", "ChildDir", "ChildDir/")).StatusCode,
            (await TransferAsync(drive, world, "MOVE", "ChildDir", "ChildDir/Inside")).StatusCode,
            (await TransferAsync(drive, world, "COPY", "ChildDir", "ChildDir/Inside")).StatusCode,
            (await TransferAsync(drive, world, "MOVE", "RFile2", "RFile1.txt", ("Overwrite", "F"))).StatusCode,
            (await TransferAsync(drive, world, "COPY", "RFile2", "Nowhere/RFile2")).StatusCode,
            (await TransferAsync(drive, world, "COPY", "none.txt", "none2.txt")).StatusCode,
            (await TransferAsync(drive, world, "COPY", "RFile2", "Copy", ("Overwrite", "maybe"))).StatusCode,
            (await TransferAsync(drive, world, "COPY", "ChildDir", "Copy", ("Depth", "1"))).StatusCode,
        ];

        CollectionAssert.AreEqual(
            new[]
            {
                HttpStatusCode.Forbidden,
                HttpStatusCode.Forbidden,
                HttpStatusCode.Forbidden,
                HttpStatusCode.Forbidden,
                HttpStatusCode.PreconditionFailed,
                HttpStatusCode.Conflict,
                HttpStatusCode.NotFound,
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
            },
            statuses
        );
        Assert.IsTrue(File.Exists(Library.FullPath("RFile2")));
    }

    [TestMethod]
    public async Task AFolderCopiedAtDepthZeroIsANewEmptyFolder()
    {
        var world = await WorldAsync(Factory());

        using var copied = await TransferAsync(Drive(world), world, "COPY", "ChildDir", "Empty", ("Depth", "0"));

        Assert.AreEqual(HttpStatusCode.Created, copied.StatusCode);
        Assert.IsEmpty(Directory.GetFileSystemEntries(Library.FullPath("Empty")));
    }

    [TestMethod]
    public async Task TheDestinationMustBeInTheSameSpaceOfThisServer()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        HttpStatusCode[] statuses =
        [
            (await DestinationAsync(drive, world, "http://elsewhere.example/dav/" + world.Slug + "/a.txt")).StatusCode,
            (await DestinationAsync(drive, world, "http://localhost:81/dav/" + world.Slug + "/a.txt")).StatusCode,
            (await DestinationAsync(drive, world, "http://localhost/dav/other-space/a.txt")).StatusCode,
            (await DestinationAsync(drive, world, "http://localhost/api/v1/a.txt")).StatusCode,
            (
                await DestinationAsync(drive, world, "http://localhost/dav/" + world.Slug + "/ChildDir/%2E%2E/a.txt")
            ).StatusCode,
            (await DestinationAsync(drive, world, "http://localhost/dav/" + world.Slug + "/a%2Fb.txt")).StatusCode,
            (await DestinationAsync(drive, world, "not an address")).StatusCode,
            (await DestinationAsync(drive, world, "")).StatusCode,
            (await DestinationAsync(drive, world, "https://localhost/dav/" + world.Slug + "/a%20b.txt")).StatusCode,
            (await DestinationAsync(drive, world, "/dav/" + world.Slug + "/c.txt")).StatusCode,
        ];

        CollectionAssert.AreEqual(
            new[]
            {
                HttpStatusCode.BadGateway,
                HttpStatusCode.BadGateway,
                HttpStatusCode.BadGateway,
                HttpStatusCode.BadGateway,
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
                HttpStatusCode.Created,
                HttpStatusCode.Created,
            },
            statuses
        );
        Assert.IsTrue(File.Exists(Library.FullPath("a b.txt")));
    }

    [TestMethod]
    public async Task DeleteOfAMissingNameIsNotFoundAndTheTopIsNeverDeleted()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        using var missing = await SendAsync(drive, "DELETE", world.At("none.txt"));
        using var top = await SendAsync(drive, "DELETE", world.At());
        using var root = await SendAsync(drive, "DELETE", "/dav/");
        using var post = await SendAsync(drive, "POST", world.At("RFile2"), new StringContent("x"));

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, top.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, root.StatusCode);
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        Assert.IsTrue(Directory.Exists(Library.Root));
    }

    [TestMethod]
    public async Task ProppatchSetsTheDatesIgnoresWindowsAttributesAndRefusesOtherProperties()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var date = new DateTime(2019, 3, 4, 5, 6, 7, DateTimeKind.Utc);

        var applied = await PatchAsync(
            drive,
            world.At("RFile2"),
            $"""
            <d:set><d:prop>
              <z:Win32LastModifiedTime>{date:R}</z:Win32LastModifiedTime>
              <z:Win32CreationTime>{date:R}</z:Win32CreationTime>
              <z:Win32LastAccessTime>{date:R}</z:Win32LastAccessTime>
              <z:Win32FileAttributes>00000020</z:Win32FileAttributes>
            </d:prop></d:set>
            """
        );
        var refused = await PatchAsync(
            drive,
            world.At("RFile1.txt"),
            "<d:set><d:prop><d:getlastmodified>Mon, 01 Jan 2001 00:00:00 GMT</d:getlastmodified>"
                + "<o:color xmlns:o=\"urn:other\">red</o:color></d:prop></d:set>"
        );

        Assert.AreEqual(date, File.GetLastWriteTimeUtc(Library.FullPath("RFile2")));
        CollectionAssert.AreEqual(new[] { "200", "200", "200", "200" }, StatusesOf(applied));
        CollectionAssert.AreEqual(new[] { "424", "403" }, StatusesOf(refused));
        Assert.AreNotEqual(2001, File.GetLastWriteTimeUtc(Library.FullPath("RFile1.txt")).Year);
    }

    [TestMethod]
    public async Task ProppatchSetsGetLastModifiedAndRefusesBodiesThatAreNotOne()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        var set = await PatchAsync(
            drive,
            world.At("ChildDir/"),
            "<d:set><d:prop><d:getlastmodified>Mon, 01 Jan 2001 00:00:00 GMT</d:getlastmodified></d:prop></d:set>"
        );
        using var notXml = await SendAsync(drive, "PROPPATCH", world.At("RFile2"), new StringContent("<d:"));
        using var entity = await SendAsync(
            drive,
            "PROPPATCH",
            world.At("RFile2"),
            new StringContent("<!DOCTYPE x [<!ENTITY e \"e\">]><d:propertyupdate xmlns:d=\"DAV:\"/>")
        );

        CollectionAssert.AreEqual(new[] { "200" }, StatusesOf(set));
        Assert.AreEqual(2001, Directory.GetLastWriteTimeUtc(Library.FullPath("ChildDir")).Year);
        Assert.AreEqual((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (notXml.StatusCode, entity.StatusCode));
    }

    [TestMethod]
    public async Task APageOfAnotherSiteGetsNoWayToWrite()
    {
        var world = await WorldAsync(Factory());
        var browser = Keep(world.Factory.CreateClient());
        var drive = Drive(world);

        using var preflight = await SendAsync(
            browser,
            "OPTIONS",
            world.At("RFile2"),
            null,
            ("Origin", "https://evil.example"),
            ("Access-Control-Request-Method", "PUT")
        );
        using var signedPreflight = await SendAsync(
            drive,
            "OPTIONS",
            world.At("RFile2"),
            null,
            ("Origin", "https://evil.example"),
            ("Access-Control-Request-Method", "PUT")
        );
        using var form = await SendAsync(drive, "POST", world.At("ChildDir"), new StringContent("a=b"));

        Assert.IsFalse(preflight.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.IsFalse(signedPreflight.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, form.StatusCode);
    }

    private Task<HttpResponseMessage> DestinationAsync(HttpClient drive, DavWorld world, string destination) =>
        SendAsync(drive, "COPY", world.At("RFile2"), null, ("Destination", destination), ("Overwrite", "F"));

    private async Task<XDocument> PatchAsync(HttpClient drive, string url, string inner)
    {
        var body = $"""<d:propertyupdate xmlns:d="DAV:" xmlns:z="{Win}">{inner}</d:propertyupdate>""";
        var response = await SendAsync(
            drive,
            "PROPPATCH",
            url,
            new StringContent(body, Encoding.UTF8, "application/xml")
        );
        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.AreEqual((HttpStatusCode)207, response.StatusCode, text);
        return XDocument.Parse(text);
    }

    private static string[] StatusesOf(XDocument document) =>
        [.. document.Descendants(D + "propstat").Select(p => p.Element(D + "status")!.Value.Split(' ')[1])];
}
