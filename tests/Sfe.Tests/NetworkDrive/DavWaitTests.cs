using Otools.Net.Sfe.Api.Endpoints.WebDav;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// What the network drive's writes wait for: a scan of their folder (tried again, then given up), and the window in
/// which a token's saves of a file keep no new version.
/// </summary>
[TestClass]
public sealed class DavWaitTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AWriteMeetingAScanIsTriedAgainUntilItPassesOrTheWaitEnds()
    {
        var attempts = 0;
        var passed = await DavScans.RetryAsync(
            () => Task.FromResult(++attempts < 3),
            busy => busy,
            TestContext.CancellationToken,
            TimeSpan.FromSeconds(10)
        );
        var tries = 0;
        var gaveUp = await DavScans.RetryAsync(
            () => Task.FromResult(++tries > 0),
            busy => busy,
            TestContext.CancellationToken,
            TimeSpan.FromMilliseconds(600)
        );

        Assert.AreEqual((false, 3), (passed, attempts));
        Assert.IsTrue(gaveUp);
        Assert.IsTrue(tries is > 1 and < 10, $"{tries} tries");
    }

    [TestMethod]
    public void ATokensSavesOfAFileKeepOneVersionPerWindow()
    {
        var time = new SteppedTime();
        var windows = new DavVersionWindows(time);

        var first = windows.Keeps(1, 7, "Docs/a.txt");
        windows.Kept(1, 7, "Docs/a.txt");
        var again = windows.Keeps(1, 7, "docs/A.TXT");
        var otherToken = windows.Keeps(1, 8, "Docs/a.txt");
        var otherSpace = windows.Keeps(2, 7, "Docs/a.txt");
        time.Now += DavVersionWindows.Window;
        var later = windows.Keeps(1, 7, "Docs/a.txt");

        Assert.IsTrue(first && otherToken && otherSpace && later);
        Assert.IsFalse(again);
    }

    private sealed class SteppedTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
