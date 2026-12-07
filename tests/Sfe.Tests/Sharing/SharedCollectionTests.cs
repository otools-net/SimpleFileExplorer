using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Collections;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Links to a collection (A3.3, agents/docs/features/collections.md): guests see the collection's name and files in
/// its order as they are at each visit, named by their ids only; files, thumbnails, books and the zip of the whole
/// collection as the link allows; the lists name the collection.
/// </summary>
[TestClass]
public sealed class SharedCollectionTests : SharedTestBase
{
    internal const string Photo = "Media/photo.jpg";
    internal const string Episode = "Media/Episode 2.mkv";
    internal const string Text = "RFile1.txt";
    internal const string Other = "RFile2";

    [TestMethod]
    public async Task AGuestSeesTheCollectionInItsOrderAsItIsNow()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var collections = new CollectionSteps(admin, Token);
        var album = await collections.CreateAsync("Holidays", [Text, Photo, Episode]);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Collection = album.Id });

        var summary = await guest.OpenOkAsync(TokenOf(made));
        var first = await guest.ItemsAsync(made.Id);
        await collections.AddAsync(album.Id, Other);
        await collections.RemoveAsync(album.Id, Text);
        await collections.MoveAsync(album.Id, Photo, Episode);
        await collections.RenameAsync(album.Id, "Summer");
        var later = await guest.ItemsAsync(made.Id);
        var renamed = await guest.OpenOkAsync(TokenOf(made));

        Assert.AreEqual(("Holidays", PublicShareKind.Collection, 3), (summary.Name, summary.Kind, summary.ItemCount));
        CollectionAssert.AreEqual(new[] { "RFile1.txt", "photo.jpg", "Episode 2.mkv" }, Names(first));
        Assert.AreEqual(3, first.Total);
        Assert.IsTrue(first.Items.All(i => int.TryParse(i.Path, out _)), "Files are named by their ids, no folder");
        CollectionAssert.AreEqual(
            new[] { "Episode 2.mkv", "photo.jpg", "RFile2" },
            Names(later),
            "Added, removed, moved"
        );
        Assert.AreEqual(("Summer", 3), (renamed.Name, renamed.ItemCount), "The collection's name now");
        Assert.IsNull(made.Path);
        Assert.AreEqual((album.Id, false), (made.CollectionId, made.ShowSubfolders), "No folders in a collection");
    }

    [TestMethod]
    public async Task ABigCollectionIsPagedByItsCursor()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var names = Enumerable.Range(0, 205).Select(i => $"Many/f{i:D3}.txt").ToList();
        foreach (var name in names)
            WriteFile(name, 1);
        var album = await new CollectionSteps(admin, Token).CreateAsync("Many", names);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Collection = album.Id });

        var first = await guest.ItemsAsync(made.Id);
        var second = await ItemsAfterAsync(guest, made.Id, first.After!);
        using var wrongCursor = await guest.GetAsync(made.Id, "/items?after=nope");

        Assert.AreEqual((200, 205), (first.Items.Count, first.Total));
        CollectionAssert.AreEqual(new[] { "f200.txt", "f201.txt", "f202.txt", "f203.txt", "f204.txt" }, Names(second));
        Assert.IsNull(second.After);
        Assert.AreEqual(HttpStatusCode.NotFound, wrongCursor.StatusCode);
    }

    [TestMethod]
    public async Task FilesAndBooksAreReadByTheirIds()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        WriteBook("Media/Trip.epub");
        var album = await new CollectionSteps(admin, Token).CreateAsync("Mixed", [Text, Photo, "Media/Trip.epub"]);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Collection = album.Id });
        var ids = (await guest.ItemsAsync(made.Id)).Items.ToDictionary(i => i.Name, i => i.Path);

        using var text = await guest.GetAsync(made.Id, GuestClient.Raw(ids["RFile1.txt"]));
        using var one = await guest.GetAsync(made.Id, $"/items?path={ids["photo.jpg"]}");
        var book = $"/epub/{EpubEntries.Token(ids["Trip.epub"])}/META-INF/container.xml";
        using var container = await guest.GetAsync(made.Id, book);

        Assert.AreEqual(HttpStatusCode.OK, text.StatusCode);
        Assert.AreEqual(10, (await text.Content.ReadAsByteArrayAsync(Token)).Length);
        Assert.AreEqual(HttpStatusCode.OK, one.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, container.StatusCode);
    }

    [TestMethod]
    public async Task TheWholeCollectionIsOneZipWithinTheLinksOptions()
    {
        var factory = Factory(s => s["Sfe:Files:MaxArchiveMegabytes"] = "1");
        var (admin, shares) = await AdminAsync(factory);
        var collections = new CollectionSteps(admin, Token);
        WriteFile("Other/photo.jpg", 5);
        var album = await collections.CreateAsync("Trip", [Photo, Text, "Other/photo.jpg"]);
        var big = await collections.CreateAsync("Big", ["Media/Holiday 2020.mp4"]);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Collection = album.Id });
        var (viewOnly, viewer) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Collection = album.Id, AllowDownload = false },
            "192.0.2.21"
        );
        var (tooBig, bigGuest) = await OpenedAsync(
            factory,
            shares,
            new PublicShareInput { Collection = big.Id },
            "192.0.2.22"
        );

        using var zip = await guest.GetAsync(made.Id, "/zip");
        var entries = Entries(await zip.Content.ReadAsByteArrayAsync(Token));
        using var refused = await viewer.GetAsync(viewOnly.Id, "/zip");
        using var large = await bigGuest.GetAsync(tooBig.Id, "/zip");

        Assert.AreEqual(HttpStatusCode.OK, zip.StatusCode);
        Assert.AreEqual("Trip.zip", zip.Content.Headers.ContentDisposition?.FileNameStar);
        CollectionAssert.AreEquivalent(new[] { "photo.jpg", "RFile1.txt", "photo (2).jpg" }, entries, "Names only");
        Assert.AreEqual(1, (await RowAsync(factory, made.Id)).DownloadCount);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        StringAssert.Contains(await viewer.TextAsync(refused), "downloads-off");
        Assert.AreEqual(HttpStatusCode.BadRequest, large.StatusCode, "Bounded as every zip of a link");
    }

    [TestMethod]
    public async Task TheListsNameTheCollection()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var collections = new CollectionSteps(admin, Token);
        var album = await collections.CreateAsync("Holidays", [Photo]);
        var made = await shares.CreateAsync(new PublicShareInput { Collection = album.Id });
        await collections.RenameAsync(album.Id, "Summer 2026");

        var own = (await shares.ListAsync()).Shares.Single();
        var detail = await shares.GetAsync(made.Id);
        var space = await GetAsync<PublicSharePage>(admin, $"{V1}/access/shares", Token);

        Assert.AreEqual("Holidays", made.CollectionName, "The name when it was made");
        Assert.AreEqual(("Summer 2026", PublicShareKind.Collection), (own.CollectionName, own.Kind));
        Assert.AreEqual("Summer 2026", detail.Share.CollectionName);
        Assert.IsEmpty(detail.Items);
        Assert.AreEqual("Summer 2026", space.Shares.Single().CollectionName);
    }

    [TestMethod]
    public async Task ACollectionLinkHasNoUploadNorFoldersOptions()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var album = await new CollectionSteps(admin, Token).CreateAsync("Holidays", [Photo]);

        var upload = await shares.TryCreateAsync(new PublicShareInput { Collection = album.Id, UploadOnly = true });
        var both = await shares.TryCreateAsync(new PublicShareInput { Collection = album.Id, Path = "Media" });
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Collection = album.Id });
        using var sent = await guest.StartDropAsync(made.Id, "x.txt", 3);
        var changed = await shares.ChangeAsync(made.Id, new PublicShareUpdate { ShowSubfolders = true });

        Assert.AreEqual(HttpStatusCode.BadRequest, upload.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, both.Status);
        Assert.AreEqual(HttpStatusCode.NotFound, sent.StatusCode, "A collection link never takes files");
        Assert.AreEqual(HttpStatusCode.OK, changed.Status);
        Assert.IsFalse((await RowAsync(factory, made.Id)).ShowSubfolders);
    }

    /// <summary>A page of a collection link after a cursor.</summary>
    internal async Task<SharedItemPage> ItemsAfterAsync(GuestClient guest, long id, string after)
    {
        using var response = await guest.GetAsync(id, $"/items?after={Uri.EscapeDataString(after)}");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await guest.TextAsync(response));
        return (await response.Content.ReadFromJsonAsync<SharedItemPage>(Json, Token))!;
    }

    internal static string[] Names(SharedItemPage page) => [.. page.Items.Select(i => i.Name)];

    /// <summary>A file of <paramref name="size"/> bytes in the library.</summary>
    internal void WriteFile(string relative, int size)
    {
        var full = Library.FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, new byte[size]);
    }

    /// <summary>A small book: its container is enough to be read.</summary>
    private void WriteBook(string relative)
    {
        using var zip = ZipFile.Open(Library.FullPath(relative), ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("META-INF/container.xml").Open());
        writer.Write("<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>");
    }

    private static List<string> Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));
        return [.. archive.Entries.Select(e => e.FullName)];
    }
}
