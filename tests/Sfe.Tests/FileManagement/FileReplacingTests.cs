using System.Diagnostics;
using Otools.Net.Sfe.Core.Files.DiskAccess;

namespace Otools.Net.Sfe.Tests.FileManagement;

/// <summary>
/// <see cref="FileReplacing"/>: a file written next to its target takes its place, also while another program holds
/// the target for a moment (on Windows, a virus scanner reading a file just written).
/// </summary>
[TestClass]
public sealed class FileReplacingTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sfe-replacing-{Guid.NewGuid():N}");

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => Directory.CreateDirectory(_root);

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public void TheNewFileTakesTheTargetsPlace()
    {
        var (temporary, target) = Files();

        FileReplacing.Move(temporary, target);

        Assert.AreEqual("new", File.ReadAllText(target));
        Assert.IsFalse(File.Exists(temporary));
    }

    [TestMethod]
    public async Task ATargetHeldForAMomentIsReplacedOnceFreed()
    {
        var (temporary, target) = Files();
        var held = Hold(target);
        var release = Task.Run(
            async () =>
            {
                await Task.Delay(300, TestContext.CancellationToken);
                await held.DisposeAsync();
            },
            TestContext.CancellationToken
        );

        FileReplacing.Move(temporary, target);
        await release;

        Assert.AreEqual("new", File.ReadAllText(target));
    }

    [TestMethod]
    public async Task TheWaitingMoveAlsoReplacesATargetHeldForAMoment()
    {
        var (temporary, target) = Files();
        var held = Hold(target);
        var release = Task.Run(
            async () =>
            {
                await Task.Delay(300, TestContext.CancellationToken);
                await held.DisposeAsync();
            },
            TestContext.CancellationToken
        );

        await FileReplacing.MoveAsync(temporary, target, TestContext.CancellationToken);
        await release;

        Assert.AreEqual("new", File.ReadAllText(target));
    }

    [TestMethod]
    public void ATargetHeldAllAlongGivesTheErrorAfterTheRetries()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("Only Windows refuses to replace a file another program has open.");
        var (temporary, target) = Files();
        using var held = Hold(target);
        var clock = Stopwatch.StartNew();

        var error = Assert.Throws<Exception>(() => FileReplacing.Move(temporary, target), "the held target");

        Assert.IsTrue(error is IOException or UnauthorizedAccessException, error.GetType().Name);
        Assert.IsGreaterThanOrEqualTo(1.4, clock.Elapsed.TotalSeconds, "tried again for about 1.5 s");
        Assert.IsTrue(File.Exists(temporary), "the new file is kept for the next try");
    }

    [TestMethod]
    public void AMissingFileIsReportedAtOnce()
    {
        var clock = Stopwatch.StartNew();

        Assert.Throws<FileNotFoundException>(() =>
            FileReplacing.Move(Path.Combine(_root, "missing.tmp"), Path.Combine(_root, "target.json"))
        );

        Assert.IsLessThan(1.0, clock.Elapsed.TotalSeconds, "no retries for a file that isn't there");
    }

    private (string Temporary, string Target) Files()
    {
        var target = Path.Combine(_root, "target.json");
        File.WriteAllText(target, "old");
        var temporary = target + ".tmp";
        File.WriteAllText(temporary, "new");
        return (temporary, target);
    }

    /// <summary>Opens the file as a virus scanner does: nobody else may change or replace it meanwhile.</summary>
    private static FileStream Hold(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);
}
