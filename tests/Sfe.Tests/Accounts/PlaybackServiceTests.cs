using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// When a report is written and when a file counts as watched (agents/docs/features/watched-and-resume.md), on a clock
/// the test moves.
/// </summary>
[TestClass]
public sealed class PlaybackServiceTests
{
    private const int User = 7;
    private const string Episode = "Media/Episode 2.mkv";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task AReportIsWrittenAgainOnceTheIntervalHasPassed()
    {
        using var library = new TestLibrary();
        await using var core = await CoreServices.CreateAsync(library);
        var clock = new SteppedClock();
        var service = new PlaybackService(
            core.Get<IDbContextFactory<SfeDbContext>>(),
            core.Get<LibraryPaths>(),
            core.Get<MarkTargets>(),
            clock
        );

        await service.ReportAsync(User, new PlaybackReport(Episode, 60, 1200), Token);
        clock.Now += PlaybackRules.MinInterval - TimeSpan.FromSeconds(1);
        var tooSoon = await service.ReportAsync(User, new PlaybackReport(Episode, 64, 1200), Token);
        clock.Now += TimeSpan.FromSeconds(1);
        var later = await service.ReportAsync(User, new PlaybackReport(Episode, 65, 1200), Token);

        Assert.AreEqual(60, tooSoon.Files!.Single().Position);
        Assert.AreEqual(65, later.Files!.Single().Position);
    }

    [TestMethod]
    public async Task TheIndexsLengthIsUsedWhenThePlayerGivesNone()
    {
        using var library = new TestLibrary();
        await using var core = await CoreServices.CreateAsync(library);
        var service = core.Get<PlaybackService>();
        await service.ReportAsync(User, new PlaybackReport(Episode, 1), Token);
        // The index learns the length; the last report is long ago.
        await using (var db = await core.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token))
        {
            var episode = db.Files.Where(f => f.Name == "Episode 2" && f.Extension == ".mkv");
            await episode.ExecuteUpdateAsync(s => s.SetProperty(f => f.Duration, 600), Token);
            var states = db.PlaybackStates;
            await states.ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, DateTime.UnixEpoch), Token);
        }

        var ended = await service.ReportAsync(User, new PlaybackReport(Episode, 590), Token);

        Assert.AreEqual(new PlaybackView(Episode, 590, 600, true), ended.Files!.Single());
    }

    [TestMethod]
    [DataRow(1150.0, 1200.0, true, "within the last 5 % of a film")]
    [DataRow(1100.0, 1200.0, false, "1 min 40 s before the end of a film")]
    [DataRow(160.0, 180.0, true, "in the last 30 s of a song")]
    [DataRow(140.0, 180.0, false, "40 s before the end of a song")]
    [DataRow(5.0, 20.0, false, "a short clip at its start")]
    [DataRow(12.0, 20.0, true, "a short clip past its middle")]
    public void AFileNearItsEndIsFinished(double position, double duration, bool finished, string why) =>
        Assert.AreEqual(finished, PlaybackRules.IsFinished(position, duration), why);

    [TestMethod]
    [DataRow(".pdf", true)]
    [DataRow("EPUB", true)]
    [DataRow(".mkv", false)]
    [DataRow(".cbz", true)]
    [DataRow("CBR", true)]
    [DataRow(".zip", false)]
    [DataRow(null, false)]
    public void PdfsBooksAndComicsAreDocuments(string? extension, bool document) =>
        Assert.AreEqual(document, PlaybackRules.IsDocument(extension), extension);

    [TestMethod]
    [DataRow(12.0, 12.0, true, "the last page")]
    [DataRow(96.0, 100.0, false, "4 pages before the end")]
    [DataRow(100.0, null, false, "no length")]
    public void ADocumentIsReadAtItsLastPage(double position, double? length, bool read, string why) =>
        Assert.AreEqual(read, PlaybackRules.IsRead(position, length), why);

    [TestMethod]
    public void NoLengthIsNeverFinished() => Assert.IsFalse(PlaybackRules.IsFinished(1000, null));

    /// <summary>A clock that only moves when told.</summary>
    private sealed class SteppedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
