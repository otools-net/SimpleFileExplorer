using System.IO.Compression;
using System.Text;
using static Otools.Net.Sfe.Client.Tests.FileStores.StoreWorld;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// What every <see cref="ISfeFileStore"/> does, run against each store on the real server: the library, a connection
/// of the <c>FakeProvider</c>, and each new provider's (a subclass making its <see cref="StoreWorld"/>). A test
/// reads <see cref="ISfeFileStore.GetCapabilitiesAsync"/> where stores may differ, and checks the refusal otherwise.
/// </summary>
public abstract class FileStoreContract
{
    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    /// <summary>Starts a server and seeds the store (<see cref="StoreWorld"/> says with what).</summary>
    protected abstract Task<StoreWorld> StartAsync(CancellationToken cancellationToken);

    [TestMethod]
    public async Task AFolderIsListedFoldersFirst()
    {
        using var world = await StartAsync(Token);

        var items = await world.Store.ListAsync(Shelf, Token).ToListAsync(Token);

        CollectionAssert.AreEqual(new[] { "Trips", "a.mp4", "b.jpg" }, items.Select(item => item.Name).ToArray());
        Assert.IsTrue(items[0].IsFolder);
        Assert.AreEqual(("Shelf/a.mp4", (long?)AContent.Length), (items[1].Path, items[1].Size));
    }

    [TestMethod]
    public async Task AnItemIsReadByItsPathAndWhatIsMissingIsNotFound()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;

        var item = await store.GetAsync("Shelf/b.jpg", Token);

        Assert.AreEqual(("b.jpg", (long?)BContent.Length), (item.Name, item.Size));
        Assert.IsTrue(await store.ExistsAsync("Shelf/Trips", Token));
        Assert.IsFalse(await store.ExistsAsync("Shelf/none.txt", Token));
        await Assert.ThrowsExactlyAsync<SfeNotFoundException>(() => store.GetAsync("Shelf/none.txt", Token));
        await Assert.ThrowsExactlyAsync<SfeNotFoundException>(() =>
            store.ListAsync("Nowhere", Token).ToListAsync(Token).AsTask()
        );
    }

    [TestMethod]
    public async Task AFileIsDownloadedWholeOrFromAnOffset()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;
        using var whole = new MemoryStream();

        var written = await store.DownloadAsync("Shelf/a.mp4", whole, cancellationToken: Token);

        Assert.AreEqual((AContent.Length, AContent), ((int)written, Encoding.UTF8.GetString(whole.ToArray())));
        if ((await store.GetCapabilitiesAsync(Token)).RangedReads)
        {
            using var stream = await store.OpenReadAsync("Shelf/a.mp4", 4, Token);
            using var reader = new StreamReader(stream);
            Assert.AreEqual("456789", await reader.ReadToEndAsync(Token));
        }
        else
        {
            await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
                store.OpenReadAsync("Shelf/a.mp4", 4, Token)
            );
        }
    }

    [TestMethod]
    public async Task AFileIsUploadedAndATakenNameRefused()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("new"));
        if (!(await store.GetCapabilitiesAsync(Token)).Uploads)
        {
            await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
                store.UploadAsync("Shelf/Trips/new.txt", content, cancellationToken: Token)
            );
            return;
        }

        var item = await store.UploadAsync("Shelf/Trips/new.txt", content, cancellationToken: Token);
        content.Position = 0;
        var refused = await Assert.ThrowsExactlyAsync<SfeConflictException>(() =>
            store.UploadAsync("Shelf/b.jpg", content, cancellationToken: Token)
        );

        Assert.AreEqual(("Shelf/Trips/new.txt", (long?)3), (item!.Path, item.Size));
        Assert.AreEqual("new", await TextAsync(store, "Shelf/Trips/new.txt"));
        Assert.AreEqual("file-exists", refused.ProblemType);
        Assert.AreEqual(BContent, await TextAsync(store, "Shelf/b.jpg"));
    }

    [TestMethod]
    public async Task AFolderIsMadeAndRenamedAndTakenNamesRefused()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;

        var made = await store.CreateFolderAsync("Shelf/New", Token);
        var renamed = await store.RenameAsync("Shelf/New", "Renamed", Token);
        var takenFolder = await Assert.ThrowsExactlyAsync<SfeConflictException>(() =>
            store.CreateFolderAsync("Shelf/Trips", Token)
        );
        var takenName = await Assert.ThrowsExactlyAsync<SfeConflictException>(() =>
            store.RenameAsync("Shelf/b.jpg", "a.mp4", Token)
        );

        Assert.AreEqual(("Shelf/New", true), (made.Path, made.IsFolder));
        Assert.AreEqual(("Shelf/Renamed", true), (renamed.Path, renamed.IsFolder));
        Assert.IsFalse(await store.ExistsAsync("Shelf/New", Token));
        Assert.AreEqual(("file-exists", "file-exists"), (takenFolder.ProblemType, takenName.ProblemType));
    }

    [TestMethod]
    public async Task ItemsAreDeletedIntoATrashOrForGood()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;
        var capabilities = await store.GetCapabilitiesAsync(Token);

        var results = await store.DeleteAsync(["Shelf/b.jpg", "Shelf/Trips"], Token);

        CollectionAssert.AreEqual(
            new[] { SfeItemStatus.Done, SfeItemStatus.Done },
            results.Select(result => result.Status).ToArray()
        );
        Assert.AreEqual(capabilities.Trash, results[0].TrashId is not null);
        Assert.IsFalse(await store.ExistsAsync("Shelf/b.jpg", Token));
        Assert.IsFalse(await store.ExistsAsync("Shelf/Trips", Token));
    }

    [TestMethod]
    public async Task AMoveIsAJobThatEnds()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;

        var job = await store.MoveAsync(["Shelf/a.mp4"], "Shelf/Trips", cancellationToken: Token);
        var status = await job.WaitAsync(cancellationToken: Token);

        Assert.AreEqual((SfeJobKind.Move, SfeJobState.Completed), (status.Kind, status.State));
        Assert.AreEqual(
            ("Shelf/Trips/a.mp4", SfeItemStatus.Done),
            (status.Results[0].NewPath, status.Results[0].Status)
        );
        Assert.IsFalse(await store.ExistsAsync("Shelf/a.mp4", Token));
        Assert.AreEqual(AContent, await TextAsync(store, "Shelf/Trips/a.mp4"));
    }

    [TestMethod]
    public async Task ACopyIsAJobThatEnds()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;
        if (await CopiesAreRefusedAsync(store))
            return;

        var job = await store.CopyAsync(["Shelf/b.jpg"], "Shelf/Trips", cancellationToken: Token);
        var status = await job.WaitAsync(cancellationToken: Token);

        Assert.AreEqual((SfeJobKind.Copy, SfeJobState.Completed), (status.Kind, status.State));
        Assert.AreEqual(
            ("Shelf/Trips/b.jpg", SfeItemStatus.Done),
            (status.Results[0].NewPath, status.Results[0].Status)
        );
        Assert.AreEqual(BContent, await TextAsync(store, "Shelf/b.jpg"));
        Assert.AreEqual(BContent, await TextAsync(store, "Shelf/Trips/b.jpg"));
    }

    [TestMethod]
    public async Task AClashIsSkippedKeptBothOrAsked()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;
        if (await CopiesAreRefusedAsync(store))
            return;
        await (await store.CopyAsync(["Shelf/b.jpg"], "Shelf/Trips", cancellationToken: Token)).WaitAsync(
            cancellationToken: Token
        );

        var skipped = await CopyAgainAsync(store, SfeConflictChoice.Skip);
        var both = await CopyAgainAsync(store, SfeConflictChoice.KeepBoth);

        Assert.AreEqual(SfeItemStatus.Skipped, skipped.Results[0].Status);
        Assert.AreEqual(SfeItemStatus.Done, both.Results[0].Status);
        Assert.AreNotEqual("Shelf/Trips/b.jpg", both.Results[0].NewPath);
        Assert.AreEqual(BContent, await TextAsync(store, both.Results[0].NewPath!));
        var asked = await store.CopyAsync(["Shelf/b.jpg"], "Shelf/Trips", cancellationToken: Token);
        if ((await store.GetCapabilitiesAsync(Token)).ConflictQuestions)
        {
            await Assert.ThrowsExactlyAsync<SfeJobConflictException>(() => asked.WaitAsync(cancellationToken: Token));
            await asked.CancelAsync(Token);
        }
        else
        {
            Assert.AreEqual(SfeItemStatus.Exists, (await asked.WaitAsync(cancellationToken: Token)).Results[0].Status);
        }
    }

    [TestMethod]
    public async Task AZipHoldsTheFilesAsked()
    {
        using var world = await StartAsync(Token);
        using var zip = new MemoryStream();

        await world.Store.DownloadZipAsync(["Shelf/a.mp4", "Shelf/b.jpg"], zip, cancellationToken: Token);

        zip.Position = 0;
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        CollectionAssert.IsSubsetOf(new[] { "a.mp4", "b.jpg" }, archive.Entries.Select(entry => entry.Name).ToArray());
    }

    /// <summary>
    /// A store that can't copy (a connection whose provider can't write) says so: true then, and the test ends there.
    /// </summary>
    private async Task<bool> CopiesAreRefusedAsync(ISfeFileStore store)
    {
        if ((await store.GetCapabilitiesAsync(Token)).Copies)
            return false;
        await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
            store.CopyAsync(["Shelf/b.jpg"], "Shelf/Trips", cancellationToken: Token)
        );
        return true;
    }

    private async Task<SfeJobStatus> CopyAgainAsync(ISfeFileStore store, SfeConflictChoice choice)
    {
        var options = new SfeJobOptions { Conflicts = choice };
        var job = await store.CopyAsync(["Shelf/b.jpg"], "Shelf/Trips", options, Token);
        return await job.WaitAsync(cancellationToken: Token);
    }

    private async Task<string> TextAsync(ISfeFileStore store, string path)
    {
        using var read = new MemoryStream();
        await store.DownloadAsync(path, read, cancellationToken: Token);
        return Encoding.UTF8.GetString(read.ToArray());
    }
}
