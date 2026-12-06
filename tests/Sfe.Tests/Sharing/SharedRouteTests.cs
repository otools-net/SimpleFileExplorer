using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Guests opening and reading public shares (agents/docs/features/public-shares.md, step A1.2): a folder, a file and
/// items; every option (downloads, sub-folders, download limit, title, password); the counters; a large folder paged.
/// </summary>
[TestClass]
public sealed class SharedRouteTests : SharedTestBase
{
    [TestMethod]
    public async Task AGuestOpensAFolderListsItReadsItsFilesAndDownloadsItAsAZip()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        var guest = Guest(factory);

        var opened = await guest.OpenOkAsync(TokenOf(made));
        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);
        var page = await guest.ItemsAsync(made.Id);
        using var photo = await guest.GetAsync(made.Id, GuestClient.Raw("photo.jpg"));
        using var zip = await guest.GetAsync(made.Id, "/zip");
        var entries = Entries(await zip.Content.ReadAsByteArrayAsync(Token));
        var row = await RowAsync(factory, made.Id);

        Assert.AreEqual((made.Id, "Media", PublicShareKind.Folder), (opened.Id, opened.Name, opened.Kind));
        Assert.AreEqual(opened, summary);
        CollectionAssert.AreEquivalent(
            new[] { "Episode 10.mkv", "Episode 2.mkv", "Holiday 2020.mp4", "photo.jpg" },
            page.Items.Select(i => i.Name).ToList()
        );
        Assert.AreEqual("photo.jpg", page.Items.Single(i => i.Name == "photo.jpg").Path, "Paths start at the share");
        Assert.AreEqual(HttpStatusCode.OK, photo.StatusCode);
        Assert.HasCount(3 * 1024, await photo.Content.ReadAsByteArrayAsync(Token));
        Assert.AreEqual(HttpStatusCode.OK, zip.StatusCode);
        Assert.AreEqual("Media.zip", zip.Content.Headers.ContentDisposition?.FileNameStar);
        CollectionAssert.IsSubsetOf(new[] { "Media/photo.jpg", "Media/Episode 2.mkv" }, entries);
        Assert.AreEqual((1, 1), (row.OpenCount, row.DownloadCount), "One open, the zip one download");
        Assert.IsNotNull(row.LastOpened);
    }

    [TestMethod]
    public async Task AShareOfOneFileGivesThatFileOnly()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media/photo.jpg", Label = "Our holiday" }
        );

        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);
        var page = await guest.ItemsAsync(made.Id);
        var whole = await guest.StatusAsync(made.Id, GuestClient.Raw(""));
        var sibling = await guest.StatusAsync(made.Id, GuestClient.Raw("Episode 2.mkv"));
        var below = await guest.StatusAsync(made.Id, GuestClient.Raw("photo.jpg/x"));

        Assert.AreEqual("Our holiday", summary.Name, "The owner's title");
        Assert.AreEqual(
            ("photo.jpg", ItemKind.Image, 3 * 1024L),
            (summary.File!.Name, summary.File.Kind, summary.File.Size)
        );
        Assert.AreEqual("photo.jpg", page.Items.Single().Name);
        Assert.AreEqual(HttpStatusCode.OK, whole);
        Assert.AreEqual(HttpStatusCode.NotFound, sibling);
        Assert.AreEqual(HttpStatusCode.NotFound, below);
    }

    [TestMethod]
    public async Task AShareOfItemsNamesThemByPosition()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Paths = ["RFile1.txt", "ChildDir"] }
        );

        var page = await guest.ItemsAsync(made.Id);
        var folder = await guest.ItemsAsync(made.Id, "1");
        using var file = await guest.GetAsync(made.Id, GuestClient.Raw("1/AFile1.txt"));
        var unknown = await guest.StatusAsync(made.Id, GuestClient.Raw("2"));
        var notANumber = await guest.StatusAsync(made.Id, GuestClient.Raw("RFile1.txt"));
        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);
        using var zip = await guest.GetAsync(made.Id, "/zip");
        var entries = Entries(await zip.Content.ReadAsByteArrayAsync(Token));

        Assert.AreEqual("0 RFile1.txt, 1 ChildDir", string.Join(", ", page.Items.Select(i => $"{i.Path} {i.Name}")));
        CollectionAssert.AreEquivalent(new[] { "1/AFile1.txt", "1/AFile2" }, folder.Items.Select(i => i.Path).ToList());
        Assert.AreEqual(HttpStatusCode.OK, file.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, unknown);
        Assert.AreEqual(HttpStatusCode.NotFound, notANumber);
        Assert.AreEqual(("Shared files", 2), (summary.Name, summary.ItemCount));
        Assert.AreEqual("Shared files.zip", zip.Content.Headers.ContentDisposition?.FileNameStar);
        CollectionAssert.IsSubsetOf(new[] { "RFile1.txt", "ChildDir/AFile1.txt" }, entries);
    }

    [TestMethod]
    public async Task WithoutDownloadsGuestsOnlyViewWhatABrowserShows()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        Library.AddFile("Media/notes.pdf", 100);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", AllowDownload = false }
        );

        var view = await guest.StatusAsync(made.Id, GuestClient.Raw("photo.jpg"));
        using var download = await guest.GetAsync(made.Id, GuestClient.Raw("photo.jpg", download: true));
        var pdf = await guest.StatusAsync(made.Id, GuestClient.Raw("notes.pdf"));
        var zip = await guest.StatusAsync(made.Id, "/zip");
        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);

        Assert.AreEqual(HttpStatusCode.OK, view);
        Assert.AreEqual(HttpStatusCode.Forbidden, download.StatusCode);
        StringAssert.Contains(await guest.TextAsync(download), "downloads-off");
        Assert.AreEqual(HttpStatusCode.Forbidden, pdf, "A file the browser would only download");
        Assert.AreEqual(HttpStatusCode.Forbidden, zip);
        Assert.IsFalse(summary.AllowDownload);
        Assert.AreEqual(0, (await RowAsync(factory, made.Id)).DownloadCount);
    }

    [TestMethod]
    public async Task WithoutSubFoldersOnlyTheFoldersOwnFilesAreGiven()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "RepeatedDir", ShowSubfolders = false }
        );

        var page = await guest.ItemsAsync(made.Id);
        var subFolder = await guest.StatusAsync(made.Id, "/items?path=ChildDir");
        var deepFile = await guest.StatusAsync(made.Id, GuestClient.Raw("ChildDir/AFile1.txt"));
        var ownFile = await guest.StatusAsync(made.Id, GuestClient.Raw("RDFile1.txt"));
        var subZip = await guest.StatusAsync(made.Id, "/zip?path=ChildDir");
        using var zip = await guest.GetAsync(made.Id, "/zip");
        var entries = Entries(await zip.Content.ReadAsByteArrayAsync(Token));

        Assert.AreEqual("RDFile1.txt, RDFile2.txt", string.Join(", ", page.Items.Select(i => i.Name)));
        Assert.AreEqual(2, page.Total);
        Assert.AreEqual(HttpStatusCode.NotFound, subFolder);
        Assert.AreEqual(HttpStatusCode.NotFound, deepFile);
        Assert.AreEqual(HttpStatusCode.OK, ownFile);
        Assert.AreEqual(HttpStatusCode.NotFound, subZip);
        Assert.IsFalse(
            entries.Any(e => e.Contains("ChildDir/", StringComparison.Ordinal) && !e.EndsWith('/')),
            string.Join(", ", entries)
        );
        Assert.IsFalse(entries.Any(e => e.StartsWith("RepeatedDir/RepeatedDir/R", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task TheDownloadLimitStopsDownloadsButNotViewing()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", DownloadLimit = 2 }
        );
        var download = GuestClient.Raw("photo.jpg", download: true);

        var first = await guest.StatusAsync(made.Id, download);
        using var resumed = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{made.Id}{download}");
        resumed.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(100, null);
        using var resuming = await guest.Http.SendAsync(resumed, Token);
        var second = await guest.StatusAsync(made.Id, "/zip");
        using var third = await guest.GetAsync(made.Id, download);
        var viewing = await guest.StatusAsync(made.Id, GuestClient.Raw("photo.jpg"));
        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);

        Assert.AreEqual(HttpStatusCode.OK, first);
        Assert.AreEqual(HttpStatusCode.PartialContent, resuming.StatusCode, "A resumed download counts no more");
        Assert.AreEqual(HttpStatusCode.OK, second);
        Assert.AreEqual(HttpStatusCode.Gone, third.StatusCode);
        StringAssert.Contains(await guest.TextAsync(third), "download-limit");
        Assert.AreEqual(HttpStatusCode.OK, viewing);
        Assert.AreEqual(0, summary.DownloadsLeft);
        Assert.AreEqual(2, (await RowAsync(factory, made.Id)).DownloadCount);
    }

    [TestMethod]
    public async Task RangesThatSendTheWholeFileCountAsDownloads()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Media", DownloadLimit = 2 }
        );
        var download = GuestClient.Raw("photo.jpg", download: true);
        async Task<HttpStatusCode> RangeAsync(string range)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{made.Id}{download}");
            request.Headers.TryAddWithoutValidation("Range", range);
            using var response = await guest.Http.SendAsync(request, Token);
            return response.StatusCode;
        }

        var several = await RangeAsync("bytes=1-5,0-");
        var suffix = await RangeAsync("bytes=-999999");
        var afterTheLimit = await RangeAsync("bytes=1-");
        var wholeAfterTheLimit = await RangeAsync("bytes=-999999");

        Assert.AreEqual(HttpStatusCode.OK, several, "Several ranges are served whole: one download");
        Assert.AreEqual(HttpStatusCode.PartialContent, suffix, "A suffix as long as the file: one download");
        Assert.AreEqual(HttpStatusCode.Gone, afterTheLimit, "The rest of a download, once the limit is reached");
        Assert.AreEqual(HttpStatusCode.Gone, wholeAfterTheLimit);
        Assert.AreEqual(2, (await RowAsync(factory, made.Id)).DownloadCount);
    }

    [TestMethod]
    public async Task APasswordIsAskedBeforeAnythingIsTold()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        var made = await shares.CreateAsync(
            new PublicShareInput
            {
                Path = "Media",
                Password = "blue-river-7",
                Label = "Secret trip",
            }
        );
        var guest = Guest(factory);

        using var asked = await guest.OpenAsync(TokenOf(made));
        var askedText = await guest.TextAsync(asked);
        var beforePassword = await guest.StatusAsync(made.Id, "/items");
        using var wrong = await guest.OpenAsync(TokenOf(made), "red-river-7");
        var opened = await guest.OpenOkAsync(TokenOf(made), "blue-river-7");
        var afterPassword = await guest.StatusAsync(made.Id, "/items");

        Assert.AreEqual(HttpStatusCode.OK, asked.StatusCode);
        Assert.IsTrue((await asked.Content.ReadFromJsonAsync<SharedOpened>(Json, Token))!.NeedsPassword);
        Assert.DoesNotContain("Secret trip", askedText, "Nothing of the share before its password");
        Assert.IsFalse(asked.Headers.Contains("Set-Cookie"));
        Assert.AreEqual(HttpStatusCode.NotFound, beforePassword);
        Assert.AreEqual(HttpStatusCode.Forbidden, wrong.StatusCode);
        StringAssert.Contains(await guest.TextAsync(wrong), "wrong-password");
        Assert.AreEqual("Secret trip", opened.Name);
        Assert.AreEqual(HttpStatusCode.OK, afterPassword);
    }

    [TestMethod]
    public async Task ALargeFolderIsListedInPages()
    {
        var factory = Factory();
        var shares = await AdminSharesAsync(factory);
        Directory.CreateDirectory(Library.FullPath("Many/sub"));
        for (var i = 0; i < 450; i++)
            File.WriteAllText(Library.FullPath($"Many/file {i:D4}.txt"), "x");
        var (made, guest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Path = "Many", ShowSubfolders = false }
        );

        var first = await guest.ItemsAsync(made.Id);
        var second = await guest.ItemsAsync(made.Id, from: first.Next!.Value);
        var last = await guest.ItemsAsync(made.Id, from: second.Next!.Value);

        Assert.AreEqual((200, 450, 200), (first.Items.Count, first.Total, first.Next));
        Assert.AreEqual(("file 0000.txt", "file 0199.txt"), (first.Items[0].Name, first.Items[^1].Name));
        Assert.AreEqual(("file 0200.txt", 400), (second.Items[0].Name, second.Next));
        Assert.AreEqual((50, null), (last.Items.Count, last.Next));
    }

    private async Task<ShareClient> AdminSharesAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory
    ) => (await AdminAsync(factory)).Shares;

    private static List<string> Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));
        return [.. archive.Entries.Select(e => e.FullName)];
    }
}
