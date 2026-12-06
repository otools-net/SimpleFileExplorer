using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Library;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Links that receive files (agents/docs/features/file-drop.md, step A2.1): guests send files into the link's folder
/// and see nothing of it; a name taken is kept as both; the link's total and largest file hold, also for uploads at
/// once; unfinished files stay out of sight and are swept; the owner's list counts what came, and the owner is told
/// once per batch.
/// </summary>
[TestClass]
public sealed class SharedDropTests : SharedTestBase
{
    private static readonly byte[] Hello = Encoding.UTF8.GetBytes("hello from a guest");

    [TestMethod]
    public async Task AGuestSendsAFileIntoTheFolderAndTheOwnerSeesItCounted()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media", fileLimit: 1024));

        var summary = await GetAsync<SharedSummary>(guest.Http, $"{Shared}/{made.Id}", Token);
        var (status, body) = await guest.SendAsync(made.Id, "letter.txt", Hello);
        var listed = (await shares.ListAsync()).Shares.Single(s => s.Id == made.Id);

        Assert.AreEqual(PublicShareKind.Drop, made.Kind);
        Assert.AreEqual((false, false, (int?)null), (made.AllowDownload, made.ShowSubfolders, made.DownloadLimit));
        Assert.AreEqual((PublicShareKind.Drop, 1024L), (summary.Kind, summary.MaxFileBytes!.Value));
        Assert.AreEqual((0, (SharedItem?)null), (summary.ItemCount, summary.File));
        Assert.AreEqual(HttpStatusCode.NoContent, status, body);
        Assert.AreEqual(Hello.Length, File.ReadAllBytes(Library.FullPath("Media/letter.txt")).Length);
        Assert.AreEqual((1, (long)Hello.Length), (listed.DroppedFiles, listed.DroppedBytes));
        Assert.IsNotNull(listed.LastDropped);
    }

    [TestMethod]
    public async Task NoGuestRouteListsOrReadsTheFolderOfADropLink()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media"));
        string[] routes =
        [
            "/items",
            "/items?path=",
            "/items?path=photo.jpg",
            GuestClient.Raw("photo.jpg"),
            GuestClient.Raw("photo.jpg", download: true),
            GuestClient.Raw(""),
            "/thumbnail?path=photo.jpg",
            "/zip",
            "/zip?path=photo.jpg",
            "/epub/-/x",
            "/epub/cGhvdG8uanBn/x",
        ];

        foreach (var route in routes)
        {
            using var response = await guest.GetAsync(made.Id, route);
            var text = await guest.TextAsync(response);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, route);
            Assert.DoesNotContain("photo", text, route);
            Assert.DoesNotContain("Episode", text, route);
        }
        using var opened = await guest.OpenAsync(TokenOf(made));
        var openedText = await guest.TextAsync(opened);
        Assert.DoesNotContain("photo", openedText, "Opening names nothing of the folder");
        Assert.DoesNotContain("\"total\"", openedText);
    }

    [TestMethod]
    public async Task ANameTakenIsKeptAsBothWithTheSameAnswer()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media"));
        var before = File.ReadAllBytes(Library.FullPath("Media/photo.jpg"));

        var taken = await guest.SendAsync(made.Id, "photo.jpg", Hello);
        var free = await guest.SendAsync(made.Id, "free.jpg", Hello);
        var again = await guest.SendAsync(made.Id, "photo.jpg", Hello);

        Assert.AreEqual((HttpStatusCode.NoContent, ""), taken);
        Assert.AreEqual(free, taken, "The answer tells nothing of the name taken");
        Assert.AreEqual(free, again);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(Library.FullPath("Media/photo.jpg")), "Never replaced");
        var photos = Directory.GetFiles(Library.FullPath("Media"), "photo*.jpg");
        Assert.HasCount(3, photos, string.Join(", ", photos));
    }

    [TestMethod]
    public async Task NamesThatAreNoPlainFileNameAreRefusedAndNothingLandsOutside()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media"));
        var outside = Directory.GetFiles(Library.Root, "*", SearchOption.AllDirectories).Length;
        string[] names =
        [
            "../escape.txt",
            "..\\escape.txt",
            "sub/inside.txt",
            "..",
            ".",
            "",
            "C:\\escape.txt",
            "\\\\server\\share\\x.txt",
            "x.txt::$DATA",
            "x.txt:hidden",
            "PHOTO~1.JPG",
            "nul",
            "trailing. ",
            "a\u0000b.txt",
        ];

        foreach (var name in names)
        {
            using var response = await guest.StartDropAsync(made.Id, name, Hello.Length);
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, $"“{name}”");
            Assert.DoesNotContain(Library.Root, await guest.TextAsync(response), "No path of the server");
        }
        Assert.AreEqual(outside, Directory.GetFiles(Library.Root, "*", SearchOption.AllDirectories).Length);
        Assert.IsEmpty(await UnfinishedAsync(factory, made.Id), "Nothing started");
    }

    [TestMethod]
    public async Task UploadsAtOnceCantPassTheTotalAndRoomComesBackWhenOneIsCancelled()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media", limit: 10_000));

        var starts = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(i => StartStatusAsync(guest, made.Id, $"part{i}.bin", 3_000))
        );
        var started = starts.Count(s => s == HttpStatusCode.Created);
        var unfinished = await UnfinishedAsync(factory, made.Id);
        var cancelled = await guest.CancelDropAsync(made.Id, unfinished[0].Id);
        var afterCancel = await StartStatusAsync(guest, made.Id, "again.bin", 3_000);
        var tooMuch = await StartStatusAsync(guest, made.Id, "more.bin", 1_001);

        Assert.AreEqual(3, started, "3 × 3 000 bytes fit in 10 000, a fourth doesn't");
        Assert.IsTrue(starts.Where(s => s != HttpStatusCode.Created).All(s => s == HttpStatusCode.Conflict));
        Assert.AreEqual(HttpStatusCode.NoContent, cancelled);
        Assert.AreEqual(HttpStatusCode.Created, afterCancel, "A cancelled file gives its room back");
        Assert.AreEqual(HttpStatusCode.Conflict, tooMuch, "1 000 bytes are left, not 1 001");
    }

    [TestMethod]
    public async Task FilesFinishedCountTowardsTheTotalAndChunksCantPassTheSize()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media", limit: 40, fileLimit: 30));

        var first = await guest.SendAsync(made.Id, "a.txt", new byte[25]);
        using var tooLarge = await guest.StartDropAsync(made.Id, "b.txt", 31);
        using var full = await guest.StartDropAsync(made.Id, "c.txt", 16);
        var small = await guest.StartDropOkAsync(made.Id, "d.txt", 10);
        using var pastTheSize = await guest.ChunkAsync(made.Id, small.Id, 0, new byte[11]);
        using var unfinished = await guest.FinishDropAsync(made.Id, small.Id);

        Assert.AreEqual(HttpStatusCode.NoContent, first.Status);
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Contains("30 bytes", await guest.TextAsync(tooLarge));
        Assert.AreEqual(HttpStatusCode.Conflict, full.StatusCode);
        Assert.Contains("drop-full", await guest.TextAsync(full));
        Assert.AreEqual(HttpStatusCode.BadRequest, pastTheSize.StatusCode, "More bytes than the size given");
        Assert.AreEqual(HttpStatusCode.BadRequest, unfinished.StatusCode, "Not fully sent");
        Assert.IsFalse(File.Exists(Library.FullPath("Media/d.txt")));
    }

    [TestMethod]
    public async Task AnUnfinishedFileStaysOutOfSightAndIsSweptWithItsRoom()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media", limit: 100));
        var upload = await guest.StartDropOkAsync(made.Id, "half.bin", 100);
        using var half = await guest.ChunkAsync(made.Id, upload.Id, 0, new byte[50]);

        var listing = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media", Token);
        var mine = await GetAsync<List<UploadInfo>>(admin, $"{V1}/files/uploads", Token);
        var all = await GetAsync<List<UploadInfo>>(admin, $"{V1}/files/uploads?all=true", Token);
        var full = await StartStatusAsync(guest, made.Id, "other.bin", 1);
        var uploads = (await SpaceServicesAsync(factory)).GetRequiredService<Uploads>();
        var swept = uploads.RemoveAbandoned(DateTimeOffset.UtcNow.AddDays(30));
        var room = await StartStatusAsync(guest, made.Id, "other.bin", 100);
        using var late = await guest.ChunkAsync(made.Id, upload.Id, 50, new byte[50]);

        Assert.AreEqual(HttpStatusCode.OK, half.StatusCode);
        Assert.IsFalse(listing.Items.Any(i => i.Name.StartsWith("half", StringComparison.Ordinal)), "Not listed");
        Assert.IsEmpty(mine, "A guest's upload is never the owner's to resume");
        Assert.AreEqual(made.Id, all.Single().ShareId, "Administrators see it, with its link");
        Assert.AreEqual(HttpStatusCode.Conflict, full, "Its full size is reserved");
        Assert.AreEqual(1, swept);
        Assert.AreEqual(HttpStatusCode.Created, room, "Swept: its room is free");
        Assert.AreEqual(HttpStatusCode.NotFound, late.StatusCode, "Its chunks are refused");
    }

    [TestMethod]
    public async Task AnUploadAnswersOnlyThroughItsOwnLinkAndNeverNamesTheFolder()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media"));
        var (other, otherGuest) = await OpenedAsync(factory, shares, Drop("ChildDir"), "192.0.2.11");
        var upload = await guest.StartDropOkAsync(made.Id, "x.bin", 10);

        using var wrongOffset = await guest.ChunkAsync(made.Id, upload.Id, 5, new byte[5]);
        var wrongOffsetText = await guest.TextAsync(wrongOffset);
        using var throughOther = await otherGuest.ChunkAsync(other.Id, upload.Id, 0, new byte[10]);
        using var finishOther = await otherGuest.FinishDropAsync(other.Id, upload.Id);
        var cancelOther = await otherGuest.CancelDropAsync(other.Id, upload.Id);
        using var ownerChunk = await admin.PutAsync(
            $"{V1}/files/uploads/{upload.Id}?offset=0",
            new ByteArrayContent(new byte[10]),
            Token
        );

        Assert.AreEqual(HttpStatusCode.Conflict, wrongOffset.StatusCode);
        Assert.DoesNotContain("Media", wrongOffsetText, "The guest's view of an upload: id, size, received");
        Assert.DoesNotContain("target", wrongOffsetText);
        Assert.AreEqual(HttpStatusCode.NotFound, throughOther.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, finishOther.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, cancelOther);
        Assert.AreEqual(HttpStatusCode.NotFound, ownerChunk.StatusCode, "Not the owner's upload either");
        Assert.HasCount(1, await UnfinishedAsync(factory, made.Id));
    }

    [TestMethod]
    public async Task AReadingLinkTakesNoFiles()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media" });

        using var response = await guest.StartDropAsync(made.Id, "x.txt", 1);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.IsFalse(File.Exists(Library.FullPath("Media/x.txt")));
    }

    [TestMethod]
    public async Task OnlyAFolderTheOwnerMayUploadIntoCanReceiveFilesWithinTheSpacesMaximum()
    {
        var factory = Factory(settings => settings["Sfe:Shares:MaxDropMegabytes"] = "2");
        var (_, shares) = await AdminAsync(factory);

        var file = await shares.TryCreateAsync(Drop("Media/photo.jpg"));
        var items = await shares.TryCreateAsync(new PublicShareInput { Paths = ["Media"], UploadOnly = true });
        var tooMuch = await shares.TryCreateAsync(Drop("Media", limit: 3L * 1024 * 1024));
        var fileOverTotal = await shares.TryCreateAsync(Drop("Media", limit: 100, fileLimit: 101));
        var byDefault = await shares.CreateAsync(new PublicShareInput { Path = "Media", UploadOnly = true });
        var changed = await shares.ChangeAsync(byDefault.Id, new PublicShareUpdate { DropLimit = 3L * 1024 * 1024 });

        Assert.AreEqual(HttpStatusCode.BadRequest, file.Status, file.Body);
        Assert.AreEqual(HttpStatusCode.BadRequest, items.Status, items.Body);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMuch.Status, tooMuch.Body);
        Assert.Contains("2 MB", tooMuch.Body);
        Assert.AreEqual(HttpStatusCode.BadRequest, fileOverTotal.Status, fileOverTotal.Body);
        Assert.AreEqual(2L * 1024 * 1024, byDefault.DropLimit, "1 GB proposed, the space's maximum is smaller");
        Assert.IsNull(byDefault.DropFileLimit);
        Assert.AreEqual(HttpStatusCode.BadRequest, changed.Status, "The maximum holds when it is changed too");
    }

    [TestMethod]
    public async Task TheOwnerTakesTheFilesThatArrivedOncePerLink()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, Drop("Media", label: "Wedding photos"));
        var (other, otherGuest) = await OpenedAsync(factory, shares, Drop("ChildDir"), "192.0.2.11");

        for (var i = 0; i < 3; i++)
            await guest.SendAsync(made.Id, $"p{i}.jpg", Hello);
        await otherGuest.SendAsync(other.Id, "q.jpg", Hello);
        var news = await TakeAsync(admin);
        var none = await TakeAsync(admin);
        await guest.SendAsync(made.Id, "p3.jpg", Hello);
        var next = await TakeAsync(admin);

        Assert.AreEqual((made.Id, "Wedding photos", "Media", 3), Line(news.Single(n => n.Id == made.Id)));
        Assert.AreEqual((other.Id, null, "ChildDir", 1), Line(news.Single(n => n.Id == other.Id)));
        Assert.IsEmpty(none, "Taken once");
        Assert.AreEqual(1, next.Single().Files, "Only the files since");
    }

    [TestMethod]
    public async Task FilesArrivingWithinTheWaitNudgeTheirOwnerOnce()
    {
        var arrivals = new DropArrivals(TimeProvider.System) { Delay = TimeSpan.FromMilliseconds(300) };
        var told = new System.Collections.Concurrent.ConcurrentBag<int>();
        arrivals.Arrived += told.Add;

        for (var i = 0; i < 5; i++)
            arrivals.Tell(7);
        arrivals.Tell(8);
        await WaitForAsync(() => told.Count >= 2);
        await Task.Delay(400, Token);
        var first = told.ToList();
        arrivals.Tell(7);
        await WaitForAsync(() => told.Count >= 3);

        CollectionAssert.AreEquivalent(new[] { 7, 8 }, first, "One nudge per owner for the whole wait");
        Assert.AreEqual(2, told.Count(owner => owner == 7), "A file after the wait starts another");
    }

    private async Task WaitForAsync(Func<bool> done)
    {
        for (var waited = 0; !done() && waited < 10_000; waited += 50)
            await Task.Delay(50, Token);
    }

    private static (long, string?, string, int) Line(DropNewsItem item) => (item.Id, item.Label, item.Path, item.Files);

    private async Task<List<DropNewsItem>> TakeAsync(HttpClient owner)
    {
        using var response = await owner.PostAsync($"{ShareClient.Mine}/received", null, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<DropNewsItem>>(Json, Token))!;
    }

    private static async Task<HttpStatusCode> StartStatusAsync(GuestClient guest, long id, string name, long size)
    {
        using var response = await guest.StartDropAsync(id, name, size);
        return response.StatusCode;
    }

    private async Task<List<UploadInfo>> UnfinishedAsync(WebApplicationFactory<Program> factory, long id) =>
        [.. (await SpaceServicesAsync(factory)).GetRequiredService<Uploads>().OfShare(id)];

    /// <summary>A link that receives files into <paramref name="path"/>.</summary>
    internal static PublicShareInput Drop(
        string path,
        long? limit = null,
        long? fileLimit = null,
        string? label = null
    ) =>
        new()
        {
            Path = path,
            UploadOnly = true,
            DropLimit = limit,
            DropFileLimit = fileLimit,
            Label = label,
        };
}
