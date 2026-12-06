using System.Net;
using System.Xml.Linq;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// PROPFIND (RFC 4918, §9.1, as agents/docs/features/webdav-server.md says): depth 0 and 1, infinity refused, no
/// Depth as 1; the properties and their absence; what is listed and what never is; folder rules at every path; the
/// addresses (virtual directory, a trusted proxy's prefix); bodies that attack the parser.
/// </summary>
[TestClass]
public sealed class DavPropfindTests : DavTestBase
{
    private const string Win32 = "urn:schemas-microsoft-com:";

    [TestMethod]
    public async Task DepthZeroIsTheFolderDepthOneItsEntriesAndNoDepthCountsAsOne()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        var zero = await MultiStatusAsync(drive, world.At("ChildDir/"), "0");
        var one = await MultiStatusAsync(drive, world.At("ChildDir"), "1");
        var none = await MultiStatusAsync(drive, world.At("ChildDir/"), depth: null);
        var file = await MultiStatusAsync(drive, world.At("RFile1.txt"), "1");
        using var infinity = await PropfindAsync(drive, world.At(), "infinity");
        using var other = await PropfindAsync(drive, world.At(), "2");

        var folder = $"/dav/{world.Slug}/ChildDir/";
        CollectionAssert.AreEqual(new[] { folder }, Hrefs(zero));
        CollectionAssert.AreEquivalent(new[] { folder, folder + "AFile1.txt", folder + "AFile2" }, Hrefs(one));
        CollectionAssert.AreEquivalent(Hrefs(one), Hrefs(none));
        CollectionAssert.AreEqual(new[] { $"/dav/{world.Slug}/RFile1.txt" }, Hrefs(file));
        Assert.AreEqual(HttpStatusCode.Forbidden, infinity.StatusCode);
        StringAssert.Contains(await infinity.Content.ReadAsStringAsync(Token), "propfind-finite-depth");
        Assert.AreEqual(HttpStatusCode.BadRequest, other.StatusCode);
    }

    [TestMethod]
    public async Task EveryItemHasItsPropertiesAndWhatItLacksIsMissing()
    {
        var world = await WorldAsync(Factory());
        var file = new FileInfo(Library.FullPath("Media/photo.jpg"));
        const string Asked = """
            <?xml version="1.0"?><d:propfind xmlns:d="DAV:" xmlns:z="urn:schemas-microsoft-com:" xmlns:x="urn:other">
            <d:prop><d:getcontentlength/><d:getetag/><d:resourcetype/><d:quota-available-bytes/>
            <d:quota-used-bytes/><z:Win32FileAttributes/><x:color/></d:prop></d:propfind>
            """;

        var all = await MultiStatusAsync(Drive(world), world.At("Media/"), "1");
        var asked = await MultiStatusAsync(Drive(world), world.At("Media/"), "1", Asked);
        var names = await MultiStatusAsync(
            Drive(world),
            world.At("Media/photo.jpg"),
            "0",
            """<d:propfind xmlns:d="DAV:"><d:propname/></d:propfind>"""
        );

        var photo = ResponseOf(all, "photo.jpg");
        Assert.AreEqual("3072", Found(photo, D + "getcontentlength")!.Value);
        Assert.AreEqual("image/jpeg", Found(photo, D + "getcontenttype")!.Value);
        Assert.AreEqual("photo.jpg", Found(photo, D + "displayname")!.Value);
        Assert.AreEqual(file.LastWriteTimeUtc.ToString("R"), Found(photo, D + "getlastmodified")!.Value);
        Assert.AreEqual($"\"{file.Length:x}-{file.LastWriteTimeUtc.Ticks:x}\"", Found(photo, D + "getetag")!.Value);
        Assert.IsTrue(Found(photo, D + "resourcetype")!.IsEmpty);
        Assert.IsNotNull(Found(ResponseOf(all, "Media/"), D + "resourcetype")!.Element(D + "collection"));
        Assert.IsNull(Found(photo, D + "quota-used-bytes"), "Quotas only when asked by name");

        var folder = ResponseOf(asked, "Media/");
        Assert.IsNotNull(Found(folder, D + "quota-available-bytes"));
        Assert.IsNotNull(Found(folder, D + "quota-used-bytes"));
        Assert.AreEqual(
            "00000000",
            Found(ResponseOf(asked, "photo.jpg"), XName.Get("Win32FileAttributes", Win32))!.Value
        );
        var missing = ResponseOf(asked, "photo.jpg")
            .Elements(D + "propstat")
            .Single(p => p.Element(D + "status")!.Value.Contains(" 404 ", StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(
            new[] { "quota-available-bytes", "quota-used-bytes", "color" },
            missing.Element(D + "prop")!.Elements().Select(e => e.Name.LocalName).ToArray()
        );
        var named = Found(ResponseOf(names, "photo.jpg"), D + "getetag");
        Assert.IsTrue(named!.IsEmpty, "propname gives names without values");
    }

    [TestMethod]
    public async Task HiddenItemsAreListedButSfesWorkAndItemsBeingWrittenNever()
    {
        var world = await WorldAsync(Factory());
        var hidden = new FileInfo(Library.AddFile(".hidden-sync-state", 4));
        if (OperatingSystem.IsWindows())
            hidden.Attributes |= FileAttributes.Hidden;
        Library.AddFile(".sfe/trash/kept.txt", 4);
        Library.AddFile("copy.jpg" + LibraryPaths.PartialSuffix, 4);
        Library.AddFile(".notes.txt.0123.sfe-tmp", 4);

        var top = Hrefs(await MultiStatusAsync(Drive(world), world.At(), "1"));
        using var work = await PropfindAsync(Drive(world), world.At(".sfe/"), "0");
        using var partial = await Drive(world).GetAsync(world.At("copy.jpg" + LibraryPaths.PartialSuffix), Token);

        CollectionAssert.Contains(top, $"/dav/{world.Slug}/.hidden-sync-state");
        Assert.IsFalse(top.Any(href => href.Contains(".sfe/", StringComparison.Ordinal)));
        Assert.IsFalse(top.Any(href => href.Contains("sfe-partial", StringComparison.Ordinal)));
        Assert.IsFalse(top.Any(href => href.Contains("sfe-tmp", StringComparison.Ordinal)));
        Assert.AreEqual(HttpStatusCode.NotFound, work.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, partial.StatusCode);
    }

    [TestMethod]
    public async Task FolderRulesApplyAtEveryPath()
    {
        var world = await WorldAsync(Factory());
        var (_, secret, users) = await UserWithDriveAsync(world, "bob");
        await SetRuleAsync(world.Admin, "Media", users.Id, FolderLevel.Hidden);
        await SetRuleAsync(world.Admin, "", users.Id, FolderLevel.Hidden);
        await SetRuleAsync(world.Admin, "RepeatedDir/ChildDir", users.Id, FolderLevel.Read);
        var bob = Drive(world.Factory, "bob", secret);

        var top = Hrefs(await MultiStatusAsync(bob, world.At(), "1"));
        var way = Hrefs(await MultiStatusAsync(bob, world.At("RepeatedDir/"), "1"));
        var seen = Hrefs(await MultiStatusAsync(bob, world.At("RepeatedDir/ChildDir/"), "1"));
        using var hiddenFolder = await PropfindAsync(bob, world.At("Media/"), "0");
        using var hiddenFile = await bob.GetAsync(world.At("RFile1.txt"), Token);
        using var beside = await PropfindAsync(bob, world.At("RepeatedDir/RDFile1.txt"), "0");

        var space = $"/dav/{world.Slug}/";
        CollectionAssert.AreEqual(new[] { space, space + "RepeatedDir/" }, top, "Only the way to what bob sees");
        CollectionAssert.AreEqual(new[] { space + "RepeatedDir/", space + "RepeatedDir/ChildDir/" }, way);
        Assert.HasCount(3, seen);
        Assert.AreEqual(HttpStatusCode.NotFound, hiddenFolder.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, hiddenFile.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, beside.StatusCode, "A file beside the way is not seen");
    }

    [TestMethod]
    public async Task TraversalsAndEncodedSeparatorsNeverLeaveTheSpace()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        // HttpClient removes dot segments itself, even encoded ones, and ASP.NET refuses %00 before any route:
        // DavTargetTests reads such addresses as sent.
        string[] paths =
        [
            "ChildDir/%2e%2e/%2e%2e/RFile1.txt",
            "ChildDir%2f..%2fRFile1.txt",
            "ChildDir%5c..%5cRFile1.txt",
            "%252e%252e/RFile1.txt",
            "RFILE1.txt::$DATA",
            ".sfe%2f..%2fRFile1.txt",
            "..%5c",
        ];

        foreach (var path in paths)
        {
            using var answer = await drive.GetAsync($"/dav/{world.Slug}/{path}", Token);
            Assert.IsTrue(answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest, path);
        }
        using var encodedSlash = await drive.GetAsync($"/dav/{world.Slug}/ChildDir%2fAFile1.txt", Token);
        Assert.AreEqual(HttpStatusCode.BadRequest, encodedSlash.StatusCode, "An encoded / is never a separator");
    }

    [TestMethod]
    public async Task HostileBodiesAreRefusedBeforeTheyCostAnything()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var laughs = """
            <?xml version="1.0"?><!DOCTYPE l [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;">]>
            <d:propfind xmlns:d="DAV:"><d:prop><d:displayname>&b;</d:displayname></d:prop></d:propfind>
            """;
        var external = """
            <?xml version="1.0"?><!DOCTYPE l [<!ENTITY x SYSTEM "file:///etc/passwd">]>
            <d:propfind xmlns:d="DAV:"><d:prop>&x;</d:prop></d:propfind>
            """;
        var deep = string.Concat(Enumerable.Repeat("<x>", 5_000)) + string.Concat(Enumerable.Repeat("</x>", 5_000));
        var many =
            "<d:propfind xmlns:d=\"DAV:\"><d:prop>"
            + string.Concat(Enumerable.Range(0, 101).Select(i => $"<d:p{i}/>"))
            + "</d:prop></d:propfind>";
        var huge = "<d:propfind xmlns:d=\"DAV:\"><d:allprop/>" + new string(' ', 70_000) + "</d:propfind>";

        foreach (var body in new[] { laughs, external, $"<d:propfind xmlns:d=\"DAV:\">{deep}</d:propfind>", many })
        {
            using var answer = await PropfindAsync(drive, world.At(), "0", body);
            Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode);
        }
        using var tooLarge = await PropfindAsync(drive, world.At(), "0", huge);
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
    }

    [TestMethod]
    public async Task HrefsTakeAPrefixFromATrustedProxyOnly()
    {
        var world = await WorldAsync(Factory());
        var fromProxy = Drive(world, "127.0.0.1");
        fromProxy.DefaultRequestHeaders.Add("X-Forwarded-Prefix", "/files");
        var fromVisitor = Drive(world, "192.0.2.30");
        fromVisitor.DefaultRequestHeaders.Add("X-Forwarded-Prefix", "/files");
        var climbing = Drive(world, "127.0.0.1");
        climbing.DefaultRequestHeaders.Add("X-Forwarded-Prefix", "/a/../b");

        var proxied = Hrefs(await MultiStatusAsync(fromProxy, world.At(), "0"));
        var direct = Hrefs(await MultiStatusAsync(fromVisitor, world.At(), "0"));
        var refused = Hrefs(await MultiStatusAsync(climbing, world.At(), "0"));

        CollectionAssert.AreEqual(new[] { $"/files/dav/{world.Slug}/" }, proxied);
        CollectionAssert.AreEqual(new[] { $"/dav/{world.Slug}/" }, direct);
        CollectionAssert.AreEqual(new[] { $"/dav/{world.Slug}/" }, refused);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreEncodedInHrefs()
    {
        var world = await WorldAsync(Factory());

        var special = await MultiStatusAsync(Drive(world), world.At("SpecialDir/"), "1");
        var top = await MultiStatusAsync(Drive(world), world.At(), "1");

        var raw = special.Descendants(D + "href").Select(h => h.Value).ToList();
        Assert.IsTrue(raw.All(href => href.All(c => c < 128 && c != ' ')), string.Join("\n", raw));
        CollectionAssert.Contains(Hrefs(special), $"/dav/{world.Slug}/SpecialDir/SDРусский.txt");
        CollectionAssert.Contains(Hrefs(top), $"/dav/{world.Slug}/100%_done[1].txt");
    }
}
