using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// PUT through the network drive (agents/docs/features/webdav-server.md, §3): a new file 201, over a file 204 with
/// its old content a previous version (one per token and file per 15 minutes, none of an empty file) and its index
/// row kept; the conditions, the client's date, chunked bodies, the limits, and nothing left of a refused one.
/// </summary>
[TestClass]
public sealed class DavPutTests : DavWriteTestBase
{
    [TestMethod]
    public async Task ANewFileIsWrittenIndexedAndToldToOpenListings()
    {
        var world = await WorldAsync(Factory());
        var browser = (await SpaceAsync(world)).GetRequiredService<LibraryBrowser>();
        List<string> told = [];
        browser.FolderChanged += folder =>
        {
            lock (told)
                told.Add(folder);
        };

        using var put = await PutAsync(Drive(world), world.At("ChildDir/new.txt"), "hello", HttpStatusCode.Created);

        Assert.AreEqual("hello", await File.ReadAllTextAsync(Library.FullPath("ChildDir/new.txt"), Token));
        Assert.IsNotNull(put.Headers.ETag);
        lock (told)
            CollectionAssert.Contains(told, "ChildDir");
        var tag = await TagAsync(world, "ChildDir/new.txt");
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "ChildDir/new.txt"));
        Assert.IsEmpty(Directory.GetFiles(Library.FullPath("ChildDir"), "*.sfe-partial"));
    }

    [TestMethod]
    public async Task AFileWrittenOverKeepsItsTagsAndFavouritesAndItsOldContentAsAVersion()
    {
        var world = await WorldAsync(Factory());
        var tag = await TagAsync(world, "RFile1.txt");
        var space = await SpaceAsync(world);
        await space.GetRequiredService<FavouriteService>().SetAsync(world.AdminId, new(["RFile1.txt"], true), Token);
        var before = await File.ReadAllTextAsync(Library.FullPath("RFile1.txt"), Token);
        var drive = Drive(world);

        await PutAsync(drive, world.At("RFile1.txt"), "first save", HttpStatusCode.NoContent);
        await PutAsync(drive, world.At("RFile1.txt"), "second save", HttpStatusCode.NoContent);

        Assert.AreEqual("second save", await File.ReadAllTextAsync(Library.FullPath("RFile1.txt"), Token));
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "RFile1.txt"));
        var item = space.GetRequiredService<LibraryBrowser>().ToItem(new FileInfo(Library.FullPath("RFile1.txt")))!;
        var marked = await space.GetRequiredService<FavouriteService>().AttachAsync(world.AdminId, [item], Token);
        Assert.IsTrue(marked[0].Favourite);
        var versions = await VersionsAsync(world, "RFile1.txt");
        Assert.HasCount(1, versions, "One version per token and file in 15 minutes");
        Assert.IsTrue(versions[0].PreviousVersion);
        Assert.AreEqual((long?)Encoding.UTF8.GetByteCount(before), versions[0].Size);
    }

    [TestMethod]
    public async Task EachTokenHasItsOwnWindowAndAnEmptyFileKeepsNoVersion()
    {
        var world = await WorldAsync(Factory());
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        await SetGroupRightsAsync(
            world.Admin,
            users,
            [.. users.Rights, "files.webdav", "files.upload", "files.delete"]
        );
        await PutAsync(Drive(world), world.At("ChildDir/empty.txt"), "", HttpStatusCode.Created);

        await PutAsync(Drive(world), world.At("ChildDir/empty.txt"), "content", HttpStatusCode.NoContent);
        await PutAsync(Drive(world), world.At("RFile2"), "admin's", HttpStatusCode.NoContent);
        await PutAsync(
            Drive(world.Factory, user.UserName, secret),
            world.At("RFile2"),
            "ann's",
            HttpStatusCode.NoContent
        );

        Assert.IsEmpty(await VersionsAsync(world, "ChildDir/empty.txt"), "Nothing to keep of an empty file");
        Assert.HasCount(2, await VersionsAsync(world, "RFile2"));
    }

    [TestMethod]
    public async Task ConditionsOnTheFileThereAreHeld()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        using var head = await SendAsync(drive, "HEAD", world.At("RFile2"));
        var etag = head.Headers.ETag!.Tag;

        await PutAsync(drive, world.At("RFile2"), "x", HttpStatusCode.PreconditionFailed, ("If-Match", "\"0-0\""));
        await PutAsync(drive, world.At("RFile2"), "x", HttpStatusCode.PreconditionFailed, ("If-None-Match", "*"));
        await PutAsync(drive, world.At("none.txt"), "x", HttpStatusCode.PreconditionFailed, ("If-Match", "*"));
        await PutAsync(drive, world.At("RFile2"), "matched", HttpStatusCode.NoContent, ("If-Match", etag));
        await PutAsync(drive, world.At("new.txt"), "new", HttpStatusCode.Created, ("If-None-Match", "*"));

        Assert.AreEqual("matched", await File.ReadAllTextAsync(Library.FullPath("RFile2"), Token));
    }

    [TestMethod]
    public async Task TheClientsDateIsKeptAndAChunkedBodyIsTaken()
    {
        var world = await WorldAsync(Factory());
        var content = new StreamContent(new MemoryStream(new byte[3_000_000]));
        content.Headers.ContentLength = null;
        var date = new DateTimeOffset(2020, 5, 17, 10, 0, 0, TimeSpan.Zero);

        using var request = new HttpRequestMessage(HttpMethod.Put, world.At("ChildDir/big.bin")) { Content = content };
        request.Headers.TransferEncodingChunked = true;
        request.Headers.Add(
            "X-OC-MTime",
            date.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)
        );
        using var response = await Drive(world).SendAsync(request, Token);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        Assert.AreEqual("accepted", response.Headers.GetValues("X-OC-MTime").Single());
        var file = new FileInfo(Library.FullPath("ChildDir/big.bin"));
        Assert.AreEqual((3_000_000L, date.UtcDateTime), (file.Length, file.LastWriteTimeUtc));
    }

    [TestMethod]
    public async Task AFileOverTheSizeAllowedIsRefusedAndNothingIsLeft()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:Files:Uploads:MaxFileSizeMegabytes"] = "1"));
        var drive = Drive(world);
        var chunked = new StreamContent(new MemoryStream(new byte[3 * 1024 * 1024]));
        chunked.Headers.ContentLength = null;

        await PutAsync(
            drive,
            world.At("ChildDir/told.bin"),
            new string('x', 2 * 1024 * 1024),
            HttpStatusCode.RequestEntityTooLarge
        );
        using var request = new HttpRequestMessage(HttpMethod.Put, world.At("ChildDir/untold.bin"))
        {
            Content = chunked,
        };
        request.Headers.TransferEncodingChunked = true;
        using var response = await drive.SendAsync(request, Token);

        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        CollectionAssert.AreEquivalent(
            new[] { "AFile1.txt", "AFile2" },
            Directory.GetFiles(Library.FullPath("ChildDir")).Select(Path.GetFileName).ToArray()
        );
    }

    [TestMethod]
    public async Task AFileTheVolumeCantHoldIsRefusedBeforeItIsRead()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:Files:MinimumFreeSpaceMegabytes"] = "2000000000"));

        await PutAsync(Drive(world), world.At("ChildDir/a.txt"), "a", HttpStatusCode.InsufficientStorage);

        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/a.txt")));
    }

    [TestMethod]
    public async Task NamesTheServerCantUseFoldersAndMissingFoldersAreRefused()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        await PutAsync(drive, world.At("ChildDir"), "x", HttpStatusCode.MethodNotAllowed);
        await PutAsync(drive, world.At("Nowhere/a.txt"), "x", HttpStatusCode.Conflict);
        await PutAsync(drive, world.At("ChildDir/a.txt.sfe-partial"), "x", HttpStatusCode.Forbidden);
        await PutAsync(drive, world.At("ChildDir/bad%3F.txt"), "x", HttpStatusCode.Forbidden);
        await PutAsync(drive, world.At(".sfe"), "x", HttpStatusCode.Forbidden);
        var range = new StringContent("x");
        range.Headers.TryAddWithoutValidation("Content-Range", "bytes 0-0/10");
        using var part = await SendAsync(drive, "PUT", world.At("RFile2"), range);

        Assert.AreEqual(HttpStatusCode.BadRequest, part.StatusCode);
    }

    [TestMethod]
    public async Task FindersOwnFilesAreTakenAndThrownAway()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);

        await PutAsync(drive, world.At("ChildDir/._photo.jpg"), "fork", HttpStatusCode.Created);
        await PutAsync(drive, world.At("ChildDir/.DS_Store"), "layout", HttpStatusCode.Created);
        using var get = await drive.GetAsync(world.At("ChildDir/._photo.jpg"), Token);
        using var delete = await SendAsync(drive, "DELETE", world.At("ChildDir/._photo.jpg"));

        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/._photo.jpg")));
        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/.DS_Store")));
        Assert.AreEqual((HttpStatusCode.NotFound, HttpStatusCode.NoContent), (get.StatusCode, delete.StatusCode));
    }

    [TestMethod]
    public async Task FindersOwnFilesAreWrittenAndListedWhenTheSpaceKeepsThem()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:WebDav:MacMetadata"] = "Keep"));

        await PutAsync(Drive(world), world.At("ChildDir/._kept.jpg"), "fork", HttpStatusCode.Created);
        var listing = await MultiStatusAsync(Drive(world), world.At("ChildDir/"));

        Assert.IsTrue(File.Exists(Library.FullPath("ChildDir/._kept.jpg")));
        CollectionAssert.Contains(Hrefs(listing), world.At("ChildDir/._kept.jpg"));
    }

    [TestMethod]
    public async Task AFileIsWrittenOnlyWithTheRightToAddFilesAndOverOneWithTheRightToDelete()
    {
        var world = await WorldAsync(Factory());
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        var drive = Drive(world.Factory, user.UserName, secret);
        await PutAsync(drive, world.At("ChildDir/nothing.txt"), "new", HttpStatusCode.Forbidden);
        await SetGroupRightsAsync(world.Admin, users, [.. users.Rights, "files.webdav", "files.upload"]);

        await PutAsync(drive, world.At("ChildDir/ann.txt"), "new", HttpStatusCode.Created);
        await PutAsync(drive, world.At("ChildDir/ann.txt"), "over", HttpStatusCode.Forbidden);
        await SetGroupRightsAsync(
            world.Admin,
            users,
            [.. users.Rights, "files.webdav", "files.upload", "files.delete"]
        );
        await PutAsync(drive, world.At("ChildDir/ann.txt"), "over", HttpStatusCode.NoContent);

        Assert.AreEqual("over", await File.ReadAllTextAsync(Library.FullPath("ChildDir/ann.txt"), Token));
        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/nothing.txt")));
        StringAssert.Contains(await LogTextAsync(world.Factory), "may not write over this file");
    }

    [TestMethod]
    public async Task TheWriteIsLoggedWithItsToken()
    {
        var world = await WorldAsync(Factory());

        await PutAsync(Drive(world), world.At("ChildDir/logged.txt"), "x", HttpStatusCode.Created);

        StringAssert.Contains(
            await LogTextAsync(world.Factory),
            $"PUT /dav/{world.Slug}/ChildDir/logged.txt answered 201 to"
        );
    }
}
