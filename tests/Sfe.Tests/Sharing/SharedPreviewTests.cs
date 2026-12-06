using System.IO.Compression;
using System.Net;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Guests reading the documents of a share to see them (agents/docs/features/public-shares.md, step A1.3b): PDF,
/// Markdown and the other types a browser would only save are read whatever the share's options, sandboxed and never
/// shown as a page; only an explicit download needs the option and counts. EPUB books are read through their own route.
/// </summary>
[TestClass]
public sealed class SharedPreviewTests : SharedTestBase
{
    [TestMethod]
    public async Task AViewOnlyShareShowsDocumentsWithoutCountingThem()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        Library.AddFile("Media/notes.pdf", 100);
        File.WriteAllText(Library.FullPath("Media/read me.md"), "# Trip\n");
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", AllowDownload = false }
        );

        using var pdf = await guest.GetAsync(made.Id, GuestClient.Raw("notes.pdf"));
        using var markdown = await guest.GetAsync(made.Id, GuestClient.Raw("read me.md"));
        using var download = await guest.GetAsync(made.Id, GuestClient.Raw("notes.pdf", download: true));

        foreach (var (name, answer) in new[] { ("pdf", pdf), ("markdown", markdown) })
        {
            Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode, name);
            Assert.AreEqual("attachment", answer.Content.Headers.ContentDisposition?.DispositionType, name);
            StringAssert.Contains(answer.Headers.GetValues("Content-Security-Policy").Single(), "sandbox", name);
            Assert.AreEqual("nosniff", string.Join(',', answer.Headers.GetValues("X-Content-Type-Options")), name);
        }
        Assert.AreEqual("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("# Trip\n", await guest.TextAsync(markdown));
        Assert.AreEqual(HttpStatusCode.Forbidden, download.StatusCode);
        StringAssert.Contains(await guest.TextAsync(download), "downloads-off");
        Assert.AreEqual(0, (await RowAsync(factory, made.Id)).DownloadCount);
    }

    [TestMethod]
    public async Task OnlyAnExplicitDownloadCountsTowardsTheLimit()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        Library.AddFile("Media/notes.pdf", 100);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", DownloadLimit = 1 }
        );
        var read = GuestClient.Raw("notes.pdf");
        var download = GuestClient.Raw("notes.pdf", download: true);

        var firstRead = await guest.StatusAsync(made.Id, read);
        var secondRead = await guest.StatusAsync(made.Id, read);
        var countedBefore = (await RowAsync(factory, made.Id)).DownloadCount;
        var first = await guest.StatusAsync(made.Id, download);
        using var second = await guest.GetAsync(made.Id, download);
        var readAfter = await guest.StatusAsync(made.Id, read);

        Assert.AreEqual((HttpStatusCode.OK, HttpStatusCode.OK, 0), (firstRead, secondRead, countedBefore));
        Assert.AreEqual(HttpStatusCode.OK, first);
        Assert.AreEqual(HttpStatusCode.Gone, second.StatusCode);
        StringAssert.Contains(await guest.TextAsync(second), "download-limit");
        Assert.AreEqual(HttpStatusCode.OK, readAfter, "Reading goes on once the limit is reached");
        Assert.AreEqual(1, (await RowAsync(factory, made.Id)).DownloadCount);
    }

    [TestMethod]
    public async Task APageOfTheLibraryIsNeverShownByAViewOnlyShare()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        File.WriteAllText(Library.FullPath("Media/evil.html"), "<script>fetch('api/v1/access/users')</script>");
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", AllowDownload = false }
        );

        using var page = await guest.GetAsync(made.Id, GuestClient.Raw("evil.html"));
        var raw = $"{Shared}/{made.Id}{GuestClient.Raw("evil.html")}";
        using var asScript = new HttpRequestMessage(HttpMethod.Get, raw);
        asScript.Headers.Add("Sec-Fetch-Dest", "script");
        using var script = await guest.Http.SendAsync(asScript, Token);

        Assert.AreEqual(HttpStatusCode.OK, page.StatusCode);
        Assert.AreEqual("attachment", page.Content.Headers.ContentDisposition?.DispositionType);
        StringAssert.Contains(page.Headers.GetValues("Content-Security-Policy").Single(), "sandbox");
        Assert.AreEqual(HttpStatusCode.NotFound, script.StatusCode);
    }

    [TestMethod]
    public async Task AGuestReadsTheFilesOfASharedBook()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        WriteBook("Media/Trip.epub");
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", AllowDownload = false }
        );
        var book = $"/epub/{EpubEntries.Token("Trip.epub")}";

        using var container = await guest.GetAsync(made.Id, $"{book}/META-INF/container.xml");
        using var chapter = await guest.GetAsync(made.Id, $"{book}/OEBPS/Chapter%201.xhtml");
        using var style = await guest.GetAsync(made.Id, $"{book}/oebps/STYLE.css");
        using var asScript = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{made.Id}{book}/OEBPS/style.css");
        asScript.Headers.Add("Sec-Fetch-Dest", "script");
        using var script = await guest.Http.SendAsync(asScript, Token);

        Assert.AreEqual(HttpStatusCode.OK, container.StatusCode);
        StringAssert.Contains(await guest.TextAsync(container), "OEBPS/content.opf");
        Assert.AreEqual(HttpStatusCode.OK, chapter.StatusCode);
        Assert.AreEqual("application/xhtml+xml", chapter.Content.Headers.ContentType?.MediaType);
        StringAssert.Contains(chapter.Headers.GetValues("Content-Security-Policy").Single(), "sandbox");
        Assert.AreEqual("text/css", style.Content.Headers.ContentType?.MediaType, "any case, as the library's books");
        Assert.AreEqual(HttpStatusCode.NotFound, script.StatusCode);
        Assert.AreEqual(0, (await RowAsync(factory, made.Id)).DownloadCount, "Reading a book is no download");
    }

    [TestMethod]
    public async Task ABookIsReadOnlyWithinTheShareAndWithItsPass()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        WriteBook("Media/Trip.epub");
        WriteBook("Other.epub");
        Library.AddFile("Media/notes.pdf", 100);
        var (folder, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media" });
        var (single, _) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media/Trip.epub" });
        var singleGuest = Guest(factory, "192.0.2.20");
        await singleGuest.OpenOkAsync(TokenOf(single));
        var stranger = Guest(factory, "192.0.2.30");
        var entry = "META-INF/container.xml";

        var own = await singleGuest.StatusAsync(single.Id, $"/epub/{SharedEndpoints.ShareOwnBook}/{entry}");
        var outside = await guest.StatusAsync(folder.Id, $"/epub/{EpubEntries.Token("../Other.epub")}/{entry}");
        var notABook = await guest.StatusAsync(folder.Id, $"/epub/{EpubEntries.Token("notes.pdf")}/x");
        var missingEntry = await guest.StatusAsync(folder.Id, $"/epub/{EpubEntries.Token("Trip.epub")}/none.xhtml");
        var badToken = await guest.StatusAsync(folder.Id, $"/epub/not-a-token!/{entry}");
        var noPass = await stranger.StatusAsync(folder.Id, $"/epub/{EpubEntries.Token("Trip.epub")}/{entry}");
        var folderOwn = await guest.StatusAsync(folder.Id, $"/epub/{SharedEndpoints.ShareOwnBook}/{entry}");

        Assert.AreEqual(HttpStatusCode.OK, own, "A share of one book names it '-'");
        Assert.AreEqual(HttpStatusCode.NotFound, outside);
        Assert.AreEqual(HttpStatusCode.NotFound, notABook);
        Assert.AreEqual(HttpStatusCode.NotFound, missingEntry);
        Assert.AreEqual(HttpStatusCode.NotFound, badToken);
        Assert.AreEqual(HttpStatusCode.NotFound, noPass);
        Assert.AreEqual(HttpStatusCode.NotFound, folderOwn, "A shared folder is no book");
    }

    /// <summary>A small EPUB: its container, package, a chapter and a style.</summary>
    private void WriteBook(string relative)
    {
        var full = Library.FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using var zip = ZipFile.Open(full, ZipArchiveMode.Create);
        void Add(string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
        Add("mimetype", "application/epub+zip");
        Add(
            "META-INF/container.xml",
            "<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>"
        );
        Add("OEBPS/content.opf", "<package/>");
        Add(
            "OEBPS/Chapter 1.xhtml",
            "<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><p>Up the ridge.</p></body></html>"
        );
        Add("OEBPS/style.css", "body { margin: 0; }");
    }
}
