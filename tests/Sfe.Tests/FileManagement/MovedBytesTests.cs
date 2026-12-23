using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Tests.FileManagement;

/// <summary>
/// The bytes a move copying to another drive shows while it runs (<see cref="CopiedBytes"/>, <see cref="MovedBytes"/>):
/// measured from the file being written, nothing for a rename on the same drive.
/// </summary>
[TestClass]
public sealed class MovedBytesTests
{
    private static readonly TimeSpan Never = Timeout.InfiniteTimeSpan;
    private string _folder = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sfe-moved-bytes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheFilesWrittenAreMeasuredWhileTheSourceIsStillThere()
    {
        var source = Write("source/a.bin", 10);
        var seen = new List<long>();
        using var copied = new CopiedBytes(Path.GetDirectoryName(source)!, seen.Add, Never);

        copied.Measure();
        CollectionAssert.AreEqual(Array.Empty<long>(), seen, "Nothing written yet");
        copied.Writing(Write("target/a.bin", 4));
        copied.Measure();
        File.AppendAllText(Path.Combine(_folder, "target/a.bin"), "123456");
        copied.Measure();
        copied.Wrote(10);
        copied.Writing(Write("target/b.bin", 3));
        copied.Measure();
        CollectionAssert.AreEqual(new long[] { 4, 10, 13 }, seen);

        // Gone: the move was a rename, or the copy has ended. Nothing more.
        Directory.Delete(Path.Combine(_folder, "source"), recursive: true);
        copied.Measure();
        Assert.HasCount(3, seen);
    }

    [TestMethod]
    public void ACopySeenRunningCountsWholeInTheJobAndARenameNotAtAll()
    {
        var job = Job();
        var source = Write("source/big.bin", 100);
        using (var moved = new MovedBytes(job, source, Never))
        {
            moved.Copied.Writing(Write("target/big.bin", 40));
            moved.Copied.Measure();
            Assert.AreEqual(100, job.BytesTotal);
            Assert.AreEqual(40, job.View().BytesDone);
            moved.Finished();
        }
        Assert.AreEqual(100, job.View().BytesDone, "Its last bytes came after the last look");

        var renamed = Write("source/small.bin", 7);
        using (var moved = new MovedBytes(job, renamed, Never))
        {
            File.Move(renamed, Path.Combine(_folder, "target/small.bin"));
            moved.Copied.Measure();
            moved.Finished();
        }
        Assert.AreEqual(100, job.BytesTotal);
        Assert.AreEqual(100, job.View().BytesDone);
    }

    [TestMethod]
    public void AFolderCopiedToAnotherDriveCountsEachFileItWrote()
    {
        Write("source/folder/one.bin", 5);
        Write("source/folder/inner/two.bin", 6);
        using var copied = new CopiedBytes(Path.Combine(_folder, "source/folder"), _ => { }, Never);

        FileTree.MoveByCopy(Path.Combine(_folder, "source/folder"), Path.Combine(_folder, "target/folder"), copied);

        Assert.AreEqual(11, copied.Finished);
        Assert.IsTrue(File.Exists(Path.Combine(_folder, "target/folder/inner/two.bin")));
    }

    private string Write(string relative, int length)
    {
        var path = Path.Combine(_folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[length]);
        return path;
    }

    private static JobRun Job() =>
        new(
            1,
            new FileJobRequest(FileJobKind.Move, ["a"], "b"),
            new FileActor(7, "tester"),
            new AllowAll(),
            new CancellationTokenSource()
        );

    private sealed class AllowAll : IFileJobAccess
    {
        public Task<bool> MayAsync(string path, string right) => Task.FromResult(true);

        public Task<bool> MayThroughoutAsync(string path, string right) => Task.FromResult(true);

        public bool IsProtected(string fullPath) => false;

        public bool IsReadOnly(string fullPath) => false;
    }
}
