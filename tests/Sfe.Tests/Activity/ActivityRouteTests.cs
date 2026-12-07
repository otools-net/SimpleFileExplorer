using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Activity;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Activity;

/// <summary>
/// What the activity keeps of each kind of operation (uploads, new files and folders, renames, moves, copies, deletes,
/// restores, tags, scans), grouped, and who may read it (agents/docs/features/activity.md).
/// </summary>
[TestClass]
public sealed class ActivityRouteTests : ActivityTestBase
{
    [TestMethod]
    public async Task EachOperationIsKeptWithWhoDidIt()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);

        await UploadAsync(admin, "ChildDir", "upload.jpg");
        await PostOkAsync(admin, $"{V1}/files/folders", new CreateFolderRequest("ChildDir", "Trip"));
        await PostOkAsync(admin, $"{V1}/files/rename", new RenameRequest("RFile1.txt", "Renamed.txt"));
        var deleted = await DeleteAsync(admin, "RFile2");
        await PostOkAsync(admin, $"{V1}/files/trash/{deleted}/restore", new { });
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, ["Media/photo.jpg"], "ChildDir"));
        await JobAsync(admin, new FileJobRequest(FileJobKind.Copy, ["ChildDir/AFile1.txt"], "SpecialDir"));
        await TagAsync(admin, "ChildDir/AFile2", "Beach");
        var list = await ReadAsync(factory, admin, ready: l => l.Items.Any(i => i.Kind == ActivityKind.Copied));

        var kinds = list.Items.Select(i => (i.Kind, i.Path)).ToList();
        CollectionAssert.IsSubsetOf(
            new[]
            {
                (ActivityKind.Added, "ChildDir"),
                (ActivityKind.Renamed, ""),
                (ActivityKind.Deleted, ""),
                (ActivityKind.Restored, ""),
                (ActivityKind.Moved, "ChildDir"),
                (ActivityKind.Copied, "SpecialDir"),
                (ActivityKind.Tagged, "ChildDir"),
            },
            kinds,
            string.Join(", ", kinds)
        );
        var added = list.Items.Where(i => i.Kind == ActivityKind.Added && i.Path == "ChildDir").ToList();
        Assert.IsTrue(added.Any(i => i.Folders && i.Names.SequenceEqual(["Trip"])), "The new folder");
        Assert.IsTrue(added.Any(i => !i.Folders && i.Names.SequenceEqual(["upload.jpg"])), "The upload");
        var renamed = list.Items.Single(i => i.Kind == ActivityKind.Renamed);
        Assert.AreEqual("RFile1.txt", renamed.Detail);
        CollectionAssert.AreEqual(new[] { "Renamed.txt" }, renamed.Names.ToArray());
        var moved = list.Items.Single(i => i.Kind == ActivityKind.Moved);
        Assert.AreEqual("Media", moved.From);
        Assert.AreEqual("Beach", list.Items.Single(i => i.Kind == ActivityKind.Tagged).Detail);
        Assert.IsTrue(list.Items.All(i => i.Actor == ActivityActor.Account && i.Mine));
        Assert.IsTrue(list.Items.All(i => i.Name == ApiClients.AdminName));
        Assert.IsTrue(list.Items.Zip(list.Items.Skip(1)).All(p => p.First.At >= p.Second.At), "Newest first");
    }

    [TestMethod]
    public async Task ManyDeletesInAFolderMakeOneLineAndABulkMoveOne()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var names = Enumerable.Range(0, 300).Select(i => $"Bulk/file{i:D3}.txt").ToList();
        foreach (var name in names)
            Library.AddFile(name, 1);
        foreach (var name in names.Take(5))
            await DeleteAsync(admin, name);

        var started = DateTime.UtcNow;
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, names.Skip(5).ToList(), "ChildDir"));
        var moveTook = DateTime.UtcNow - started;
        var list = await ReadAsync(factory, admin, ready: l => l.Items.Any(i => i.Kind == ActivityKind.Moved));

        var deleted = list.Items.Single(i => i.Kind == ActivityKind.Deleted);
        Assert.AreEqual(5, deleted.Count);
        Assert.AreEqual("Bulk", deleted.Path);
        Assert.HasCount(5, deleted.Names);
        var moved = list.Items.Single(i => i.Kind == ActivityKind.Moved);
        Assert.AreEqual(295, moved.Count, "One line for the whole move");
        Assert.AreEqual("Bulk", moved.From);
        Assert.IsTrue(moveTook < TimeSpan.FromSeconds(30), $"{moveTook}");
    }

    [TestMethod]
    public async Task ReadersSeeOnlyTheLinesOfFoldersTheyMaySee()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        Library.AddFile("Shared/Secret/a.txt", 1);
        Library.AddFile("Shared/Open/b.txt", 1);
        Library.AddFile("Shared/c.txt", 1);
        await RuleAsync(admin, "Media", FolderLevel.Hidden);
        await RuleAsync(admin, "Shared/Secret", FolderLevel.Hidden);
        await DeleteAsync(admin, "Media/photo.jpg");
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, ["Shared/Secret", "Shared/Open"], "ChildDir"));
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, ["Media/Episode 2.mkv"], "ChildDir"));
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, ["Shared/c.txt"], "Media"));
        await RuleAsync(admin, "ChildDir/Secret", FolderLevel.Hidden);

        var all = await ReadAsync(factory, admin, ready: l => l.Items.Count(i => i.Kind == ActivityKind.Moved) == 3);
        var seen = await ReadAsync(factory, alice);

        Assert.HasCount(4, all.Items);
        Assert.IsFalse(seen.Items.Any(i => i.Path == "Media"), "A hidden folder's lines are left out");
        var folders = seen.Items.Single(i => i.Folders);
        Assert.AreEqual(1, folders.Count, "Only the folders the reader may see are counted");
        CollectionAssert.AreEqual(new[] { "Open" }, folders.Names.ToArray());
        var episode = seen.Items.Single(i => i.Names.Contains("Episode 2.mkv"));
        Assert.IsNull(episode.From, "Where it came from is hidden");
        Assert.IsFalse(seen.Items.Any(i => i.Mine));
        Assert.AreEqual(ApiClients.AdminName, episode.Name);
    }

    [TestMethod]
    public async Task AFolderPageHoldsItsFoldersBelowAndPagesGoOnByKey()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await PostOkAsync(admin, $"{V1}/files/folders", new CreateFolderRequest("RepeatedDir/ChildDir", "Deep"));
        await DeleteAsync(admin, "RepeatedDir/RDFile1.txt");
        await DeleteAsync(admin, "ChildDir/AFile1.txt");
        await PostOkAsync(admin, $"{V1}/files/rename", new RenameRequest("RepeatedDir/RDFile2.txt", "x.txt"));
        await PostOkAsync(admin, $"{V1}/files/rename", new RenameRequest("RFile1.txt", "y.txt"));

        var folder = await ReadAsync(factory, admin, "?path=RepeatedDir");
        var first = await GetAsync<ActivityList>(admin, $"{Url}?path=RepeatedDir&limit=2");
        var second = await GetAsync<ActivityList>(admin, $"{Url}?path=RepeatedDir&limit=2&before={first.Next}");
        var deletes = await GetAsync<ActivityList>(admin, $"{Url}?kinds=deleted,unknown");
        using var missing = await admin.GetAsync($"{Url}?path=Nowhere/../../outside", Token);

        CollectionAssert.AreEquivalent(
            new[] { "RepeatedDir", "RepeatedDir", "RepeatedDir/ChildDir" },
            folder.Items.Select(i => i.Path).ToArray()
        );
        Assert.HasCount(2, first.Items);
        Assert.IsNotNull(first.Next);
        Assert.HasCount(1, second.Items);
        Assert.IsNull(second.Next);
        CollectionAssert.AreEqual(
            folder.Items.Select(i => i.Id).ToArray(),
            first.Items.Concat(second.Items).Select(i => i.Id).ToArray()
        );
        Assert.IsTrue(deletes.Items.All(i => i.Kind == ActivityKind.Deleted));
        Assert.HasCount(2, deletes.Items);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [TestMethod]
    public async Task LinesFollowAFolderRenamedOrMoved()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await DeleteAsync(admin, "RepeatedDir/ChildDir/AFile1.txt");
        await JobAsync(admin, new FileJobRequest(FileJobKind.Copy, ["RFile1.txt"], "RepeatedDir/RepeatedDir"));
        await ReadAsync(factory, admin, ready: l => l.Items.Count == 2);

        await PostOkAsync(admin, $"{V1}/files/rename", new RenameRequest("RepeatedDir", "Renamed"));
        await JobAsync(admin, new FileJobRequest(FileJobKind.Move, ["Renamed"], "ChildDir"));
        var list = await ReadAsync(factory, admin, "?kinds=deleted,copied");

        CollectionAssert.AreEquivalent(
            new[] { "ChildDir/Renamed/ChildDir", "ChildDir/Renamed/RepeatedDir" },
            list.Items.Select(i => i.Path).ToArray()
        );
    }

    [TestMethod]
    public async Task AScanTellsTheFilesItFoundFolderByFolderAndNobodyDidIt()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        for (var i = 0; i < 12; i++)
            Library.AddFile($"Photos/2026/p{i}.jpg", 1);
        Library.AddFile("Photos/other.jpg", 1);

        await ScanAsync(admin);
        var list = await ReadAsync(factory, admin, "?path=Photos", l => l.Items.Count == 2);

        var lines = list.Items.OrderByDescending(i => i.Count).ToList();
        Assert.HasCount(2, lines);
        Assert.AreEqual("Photos/2026", lines[0].Path);
        Assert.AreEqual(12, lines[0].Count);
        Assert.HasCount(5, lines[0].Names);
        Assert.AreEqual(ActivityActor.None, lines[0].Actor);
        Assert.IsNull(lines[0].Name);
    }

    [TestMethod]
    public async Task VisitorsMayNotReadItAndItCanBeTurnedOff()
    {
        var factory = Factory(settings => settings["Sfe:Files:Activity:Enabled"] = "false");
        var admin = await ApiClients.SetUpAsync(factory, Token);
        using (var open = await admin.PutAsJsonAsync($"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        var visitor = ApiClients.Create(factory);

        await DeleteAsync(admin, "RFile1.txt");
        var list = await ReadAsync(factory, admin);
        using var refused = await visitor.GetAsync(Url, Token);
        visitor.Dispose();

        Assert.IsEmpty(list.Items, "Nothing kept while it is off");
        Assert.IsFalse(RightCatalog.Find(Rights.ViewActivity)!.GuestAllowed);
        Assert.IsTrue(refused.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
    }

    private async Task UploadAsync(HttpClient client, string folder, string name)
    {
        var content = new byte[] { 1, 2, 3 };
        using var started = await client.PostAsJsonAsync(
            $"{V1}/files/uploads",
            new UploadStart(folder, name, content.Length),
            Json,
            Token
        );
        var upload = (await started.Content.ReadFromJsonAsync<UploadInfo>(Json, Token))!;
        using var bytes = new ByteArrayContent(content);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using (var chunk = await client.PutAsync($"{V1}/files/uploads/{upload.Id}?offset=0", bytes, Token))
            Assert.AreEqual(HttpStatusCode.OK, chunk.StatusCode);
        await PostOkAsync(client, $"{V1}/files/uploads/{upload.Id}/finish", new UploadFinish());
    }

    private async Task<int?> DeleteAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/files/delete", new DeleteRequest([path]), Json, Token);
        var results = (await response.Content.ReadFromJsonAsync<DeleteResults>(Json, Token))!;
        Assert.AreEqual(Core.Files.FileChanges.FileOperationStatus.Done, results.Items.Single().Status);
        return results.Items.Single().TrashId;
    }

    private async Task JobAsync(HttpClient client, FileJobRequest request)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/files/jobs", request, Json, Token);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        var id = (await response.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!.Id;
        var until = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < until)
        {
            var job = (await client.GetFromJsonAsync<FileJobView>($"{V1}/files/jobs/{id}", Json, Token))!;
            if (job.State is FileJobState.Completed or FileJobState.Cancelled)
            {
                Assert.IsTrue(job.Results.All(r => r.Status == Core.Files.FileChanges.FileOperationStatus.Done));
                return;
            }
            await Task.Delay(50, Token);
        }
        Assert.Fail($"Job {id} did not end");
    }

    private async Task TagAsync(HttpClient client, string path, string tag)
    {
        using var created = await client.PostAsJsonAsync($"{V1}/tags", new TagInput(tag), Json, Token);
        var id = (await created.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!.Id;
        await PostOkAsync(client, $"{V1}/file-tags", new FileTagChange([path], Add: [id]));
    }

    private async Task ScanAsync(HttpClient client)
    {
        using (var scan = await client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Json, Token))
            scan.EnsureSuccessStatusCode();
        var until = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < until)
        {
            var status = await GetAsync<Core.Indexing.ScanStatus>(client, $"{V1}/scan");
            if (status.State != Core.Indexing.ScanState.Running)
                return;
            await Task.Delay(50, Token);
        }
        Assert.Fail("The scan did not end");
    }
}
