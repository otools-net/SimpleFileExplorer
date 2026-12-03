using Otools.Net.Sfe.Core.Sync;
using Otools.Net.Sfe.Core.Sync.RunFiles;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>The files of one item per line a sync run writes: read back whole, or a page at a time.</summary>
[TestClass]
public sealed class SyncLinesTests
{
    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _folder = Directory.CreateTempSubdirectory("sfe-sync-lines-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public async Task ItemsAreReadBackInOrderAndPaged()
    {
        var path = Path.Combine(_folder, "made", "list.jsonl");
        await using (var writer = new SyncLineWriter<SyncListItem>(path))
        {
            for (var i = 0; i < 5; i++)
                await writer.WriteAsync(new SyncListItem(SyncAction.Copy, $"é/{i}.txt", false, i, null), Cancel);
        }

        var all = new List<SyncListItem>();
        await foreach (var item in SyncLines.ReadAsync<SyncListItem>(path, Cancel))
            all.Add(item);
        var first = await SyncLines.PageAsync<SyncListItem>(path, 0, 2, Cancel);
        var second = await SyncLines.PageAsync<SyncListItem>(path, first.Next!.Value, 2, Cancel);
        var last = await SyncLines.PageAsync<SyncListItem>(path, second.Next!.Value, 2, Cancel);

        Assert.HasCount(5, all);
        Assert.AreEqual("é/4.txt", all[4].Path);
        CollectionAssert.AreEqual(new[] { "é/0.txt", "é/1.txt" }, first.Items.Select(i => i.Path).ToArray());
        CollectionAssert.AreEqual(new[] { "é/2.txt", "é/3.txt" }, second.Items.Select(i => i.Path).ToArray());
        Assert.HasCount(1, last.Items);
        Assert.IsNull(last.Next);
    }

    [TestMethod]
    public async Task ALineStillBeingWrittenIsLeftForTheNextPage()
    {
        var path = Path.Combine(_folder, "list.jsonl");
        await File.WriteAllTextAsync(
            path,
            "{\"action\":\"delete\",\"path\":\"a\",\"folder\":true,\"size\":3,\"files\":2}\n{\"action\":\"co",
            Cancel
        );

        var (items, next) = await SyncLines.PageAsync<SyncListItem>(path, 0, 10, Cancel);
        var beyond = await SyncLines.PageAsync<SyncListItem>(path, 10_000, 10, Cancel);

        Assert.AreEqual(new SyncListItem(SyncAction.Delete, "a", true, 3, 2), items.Single());
        Assert.IsNotNull(next, "More is coming");
        Assert.IsEmpty(beyond.Items);
        Assert.IsNull(beyond.Next);
    }
}
