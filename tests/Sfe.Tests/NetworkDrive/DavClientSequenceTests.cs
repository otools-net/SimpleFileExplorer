using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The lock sequences of clients that can't be recorded here (no Windows WebClient over https, no Mac), written from
/// their published behaviour (Microsoft's MS-WDV, what Finder is known to send; agents/docs/features/webdav-server.md,
/// §6): each step's status as the client needs it.
/// </summary>
[TestClass]
public sealed class DavClientSequenceTests : DavLockTestBase
{
    private const string Win32Patch =
        "<?xml version=\"1.0\" encoding=\"utf-8\" ?><D:propertyupdate xmlns:D=\"DAV:\" "
        + "xmlns:Z=\"urn:schemas-microsoft-com:\"><D:set><D:prop>"
        + "<Z:Win32CreationTime>Sun, 06 Dec 2026 10:00:00 GMT</Z:Win32CreationTime>"
        + "<Z:Win32LastModifiedTime>Sun, 06 Dec 2026 10:00:00 GMT</Z:Win32LastModifiedTime>"
        + "<Z:Win32FileAttributes>00000020</Z:Win32FileAttributes>"
        + "</D:prop></D:set></D:propertyupdate>";

    /// <summary>
    /// Explorer copying a file in: an empty PUT, LOCK, the content with the token, Windows' dates, UNLOCK.
    /// </summary>
    [TestMethod]
    public async Task WindowsExplorerCopiesAFileIn()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var url = world.At("ChildDir/Holiday.jpg");

        using var root = await SendAsync(drive, "OPTIONS", "/");
        using var empty = await SendAsync(drive, "PUT", url, new ByteArrayContent([]));
        var token = await LockedAsync(drive, url, LockBody(owner: "<D:href>PC\\ann</D:href>"));
        using var content = await SendAsync(drive, "PUT", url, new StringContent("picture"), If(token));
        using var dates = await SendAsync(
            drive,
            "PROPPATCH",
            url,
            new StringContent(Win32Patch, Encoding.UTF8, "text/xml"),
            If(token)
        );
        using var unlocked = await UnlockAsync(drive, url, token);

        Assert.AreEqual("1, 2", root.Headers.GetValues("DAV").Single());
        Assert.AreEqual(HttpStatusCode.Created, empty.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, content.StatusCode);
        Assert.AreEqual((HttpStatusCode)207, dates.StatusCode, await dates.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.NoContent, unlocked.StatusCode);
        Assert.AreEqual("picture", await File.ReadAllTextAsync(Library.FullPath("ChildDir/Holiday.jpg"), Token));
    }

    /// <summary>
    /// Office saving a new document: LOCK of a name not there (an empty file made, 201), PUT with the token, then a
    /// second program's LOCK refused while Office holds it, a refresh, UNLOCK.
    /// </summary>
    [TestMethod]
    public async Task OfficeSavesANewDocument()
    {
        var world = await WorldAsync(Factory());
        var office = Drive(world);
        var other = Drive(world, "192.0.2.21");
        var url = world.At("Report.docx");

        using var created = await LockAsync(office, url, null, ("Timeout", "Second-3600"));
        var token = created.Headers.GetValues("Lock-Token").Single().Trim('<', '>');
        using var saved = await SendAsync(office, "PUT", url, new StringContent("document"), If(token));
        using var refused = await LockAsync(other, url);
        using var refreshed = await SendAsync(office, "LOCK", url, null, If(token), ("Timeout", "Second-3600"));
        using var unlocked = await UnlockAsync(office, url, token);
        using var afterwards = await LockAsync(other, url);

        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, unlocked.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, afterwards.StatusCode);
    }

    /// <summary>
    /// Finder copying a file in: its AppleDouble file first (thrown away), LOCK of the new name, the content in chunks
    /// with the token and its expected length, the AppleDouble file locked and written too, UNLOCKs.
    /// </summary>
    [TestMethod]
    public async Task FinderCopiesAFileIn()
    {
        var world = await WorldAsync(Factory());
        var finder = Drive(world);
        var url = world.At("Beach.mov");
        var apple = world.At("._Beach.mov");

        using var appleFirst = await SendAsync(finder, "PUT", apple, new ByteArrayContent([]));
        var token = await LockedAsync(finder, url, null, ("Timeout", "Second-600"), ("Depth", "0"));
        var appleToken = await LockedAsync(finder, apple, null, ("Timeout", "Second-600"), ("Depth", "0"));
        var chunked = new StreamContent(new MemoryStream(Encoding.ASCII.GetBytes("movie bytes")));
        chunked.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var body = await SendAsync(
            finder,
            "PUT",
            url,
            chunked,
            If(token),
            ("X-Expected-Entity-Length", "11"),
            ("Transfer-Encoding", "chunked")
        );
        using var appleBody = await SendAsync(finder, "PUT", apple, new ByteArrayContent([1, 2]), If(appleToken));
        using var unlocked = await UnlockAsync(finder, url, token);
        using var appleUnlocked = await UnlockAsync(finder, apple, appleToken);

        Assert.AreEqual(HttpStatusCode.Created, appleFirst.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, body.StatusCode, await body.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.Created, appleBody.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, unlocked.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, appleUnlocked.StatusCode);
        Assert.AreEqual("movie bytes", await File.ReadAllTextAsync(Library.FullPath("Beach.mov"), Token));
        Assert.IsFalse(File.Exists(Library.FullPath("._Beach.mov")));
    }
}
