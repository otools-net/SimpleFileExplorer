using System.Buffers.Binary;
using System.IO.Hashing;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// The files' fingerprints (version 2: first and last megabyte and size), and indexes upgraded from version 1 (the
/// SHA-1 of the first megabyte, before 2.0).
/// </summary>
[TestClass]
public sealed class FileFingerprintTests
{
    private const int Chunk = FileFingerprint.ChunkSize;
    private const string OldFingerprint = "0123456789ABCDEF0123456789ABCDEF01234567";

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ALargeFileIsHashedByItsFirstAndLastMegabyteAndItsSize()
    {
        var bytes = Pattern(3 * Chunk + 5);
        var path = _library.FullPath("large.bin");
        await File.WriteAllBytesAsync(path, bytes, Token);

        var expected = Expected(bytes.AsSpan(0, Chunk), bytes.AsSpan(bytes.Length - Chunk), bytes.Length);

        Assert.AreEqual(expected, await FileFingerprint.ComputeAsync(path, Token));
        Assert.AreEqual(34, expected.Length);
        Assert.IsTrue(FileFingerprint.IsCurrent(expected));
    }

    [TestMethod]
    public async Task AFileUnderTwoMegabytesIsHashedWholeOnce()
    {
        var bytes = Pattern(Chunk + 4096);
        var path = _library.FullPath("medium.bin");
        await File.WriteAllBytesAsync(path, bytes, Token);

        Assert.AreEqual(
            Expected(bytes.AsSpan(0, Chunk), bytes.AsSpan(Chunk), bytes.Length),
            await FileFingerprint.ComputeAsync(path, Token)
        );
        var small = _library.FullPath("small.txt");
        await File.WriteAllTextAsync(small, "a", Token);
        Assert.AreEqual(Expected("a"u8, [], 1), await FileFingerprint.ComputeAsync(small, Token));
    }

    [TestMethod]
    public async Task FilesWithTheSameFirstMegabyteDifferByTheirEndOrSize()
    {
        var bytes = new byte[3 * Chunk];
        await File.WriteAllBytesAsync(_library.FullPath("a.bin"), bytes, Token);
        bytes[^1] = 1;
        await File.WriteAllBytesAsync(_library.FullPath("b.bin"), bytes, Token);
        await File.WriteAllBytesAsync(_library.FullPath("c.bin"), new byte[3 * Chunk + 1], Token);

        var fingerprints = new HashSet<string>();
        foreach (var name in new[] { "a.bin", "b.bin", "c.bin" })
            fingerprints.Add(await FileFingerprint.ComputeAsync(_library.FullPath(name), Token));

        Assert.HasCount(3, fingerprints);
    }

    [TestMethod]
    public void OldFingerprintsAreNotCurrent()
    {
        Assert.IsFalse(FileFingerprint.IsCurrent(OldFingerprint));
        Assert.IsFalse(FileFingerprint.IsCurrent(null));
        Assert.IsTrue(FileFingerprint.IsCurrent("2:" + new string('0', 32)));
    }

    [TestMethod]
    public async Task AnIndexOfOldFingerprintsIsClearedAtStartAndScannedAgain()
    {
        TestLibrary.RequireSqlite();
        await ScanAsync();
        string kept;
        await using (var db = await DbAsync())
        {
            kept = (await db.Files.FirstAsync(f => f.Name == "photo" && f.Extension == ".jpg", Token)).Sha1!;
            // As versions before 2.0 left them; hexadecimal digits on both sides of "2:" ("1…", "2A…", "F…").
            await db.Database.ExecuteSqlAsync($"UPDATE Files SET Sha1 = {OldFingerprint}", Token);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE Files SET Sha1 = '2A' || substr(Sha1, 3) WHERE Id % 3 = 1",
                Token
            );
            await db.Database.ExecuteSqlAsync(
                $"UPDATE Files SET Sha1 = 'F' || substr(Sha1, 2) WHERE Id % 3 = 2",
                Token
            );
            await db.Database.ExecuteSqlAsync(
                $"UPDATE Files SET Sha1 = {kept} WHERE Name = 'photo' AND Extension = '.jpg'",
                Token
            );
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);

        await using (var db = await DbAsync())
        {
            var left = await db.Files.Where(f => f.Sha1 != null).Select(f => f.Sha1).ToListAsync(Token);
            CollectionAssert.AreEqual(new[] { kept }, left, "Only the current fingerprint is kept.");
        }
        await ScanAsync();
        await using (var db = await DbAsync())
        {
            var fingerprints = await db.Files.Select(f => f.Sha1).ToListAsync(Token);
            Assert.IsTrue(fingerprints.All(FileFingerprint.IsCurrent), "The next scan makes them again.");
        }
    }

    [TestMethod]
    public async Task AMissingFileWithAnOldFingerprintIsRelinkedByName()
    {
        TestLibrary.RequireSqlite();
        var tags = _services.Get<TagService>();
        var tag = (await tags.CreateAsync(new TagInput("Beach"), Token)).Tag!.Id;
        await ScanAsync();
        await tags.ChangeFileTagsAsync(new FileTagChange(["Media/photo.jpg"], Add: [tag]), Token);
        // Gone while a version before 2.0 ran: recorded with its old fingerprint.
        var away = Path.Combine(_library.Root + "-away", "photo.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(away)!);
        File.Move(_library.FullPath("Media/photo.jpg"), away);
        try
        {
            Assert.AreEqual(1, (await ScanAsync()).Missing);
            await using (var db = await DbAsync())
                await db.Database.ExecuteSqlAsync($"UPDATE MissingFiles SET Sha1 = {OldFingerprint}", Token);

            Directory.CreateDirectory(_library.FullPath("Albums"));
            File.Move(away, _library.FullPath("Albums/photo.jpg"));

            Assert.AreEqual(1, (await ScanAsync()).Relinked);
            CollectionAssert.AreEqual(
                new[] { tag },
                (await tags.GetFileTagsAsync("Albums/photo.jpg", Token))!.Tags.Select(t => t.Id).ToArray()
            );
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(away)!, recursive: true);
        }
    }

    private static string Expected(ReadOnlySpan<byte> head, ReadOnlySpan<byte> tail, long size)
    {
        var hash = new XxHash128();
        hash.Append(head);
        hash.Append(tail);
        var length = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(length, size);
        hash.Append(length);
        return "2:" + Convert.ToHexString(hash.GetCurrentHash());
    }

    private static byte[] Pattern(int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
            bytes[i] = (byte)(i * 7 + i / 251);
        return bytes;
    }

    private async Task<ScanStatus> ScanAsync()
    {
        var coordinator = _services.Get<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
        var status = coordinator.Status;
        Assert.AreEqual(ScanState.Completed, status.State, status.Message);
        return status;
    }

    private Task<SfeDbContext> DbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
}
