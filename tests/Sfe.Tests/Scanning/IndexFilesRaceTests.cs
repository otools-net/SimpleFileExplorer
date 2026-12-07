using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// Files indexed outside scans by several requests at once (<see cref="DirectoryIndexer.IndexFilesAsync"/>): a player
/// reporting where it paused while a marker is added to the same new video, a favourite and a tag at once.
/// </summary>
[TestClass]
public sealed class IndexFilesRaceTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RequestsIndexingTheSameNewFileAtOnceAllGetItsId()
    {
        using var library = new TestLibrary();
        await using var core = await CoreServices.CreateAsync(library);
        var indexer = core.Get<DirectoryIndexer>();

        for (var round = 0; round < 3; round++)
        {
            var file = library.AddFile($"New {round}/Inner/clip.mkv", 10);
            var results = await Task.WhenAll(
                Enumerable
                    .Range(0, 6)
                    .Select(_ => Task.Run(() => indexer.IndexFilesAsync([file], TestContext.CancellationToken)))
            );
            var ids = results.Select(r => r[file]).Distinct().ToList();
            Assert.HasCount(1, ids, $"Round {round}: one row, the same id for every request");
        }
    }
}
