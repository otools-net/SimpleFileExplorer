using System.Buffers.Binary;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Reading;
using Otools.Net.Sfe.Core.Files.Compression.Writing;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// Reading a zip's central directory (<see cref="ZipDirectory"/>): what a damaged or unusual end record or directory
/// gives, each refusal by its message, and data added before the zip.
/// </summary>
[TestClass]
public sealed class ZipDirectoryTests
{
    private string _folder = "";

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Create()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sfe-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Delete() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AFileTooShortIsNotAZip() =>
        Assert.AreEqual("The file is too short to be a zip.", Refusal(new byte[10]));

    [TestMethod]
    public void ASplitZipIsRefused() =>
        Assert.AreEqual(
            "The zip is split into several files (.z01, .z02…): SFE reads only whole zips.",
            Refusal(PatchEnd(Zip(), 4, (ushort)1))
        );

    [TestMethod]
    public void ADirectoryLargerThanTheFileIsRefused() =>
        Assert.AreEqual(
            "The zip's directory claims to be larger than the file: it is broken.",
            Refusal(PatchEnd(Zip(), 12, 1_000_000u))
        );

    [TestMethod]
    public void ADirectoryNotWhereItSaysIsRefused() =>
        Assert.AreEqual(
            "The zip's directory is not where it says: it is broken.",
            Refusal(PatchEnd(Zip(), 16, 1_000_000u))
        );

    [TestMethod]
    public void MoreEntriesThanTheDirectoryHoldsAreRefused() =>
        Assert.AreEqual(
            "The zip's directory claims more entries than it can hold: it is broken.",
            Refusal(PatchEnd(Zip(), 10, (ushort)1000))
        );

    [TestMethod]
    public void AMissingZip64EndIsRefused()
    {
        var zip = Zip();
        var end = EndAt(zip);
        var locator = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(locator, 0x07064b50);
        BinaryPrimitives.WriteUInt32LittleEndian(locator.AsSpan(16), 1);

        Assert.AreEqual(
            "The zip's Zip64 directory is missing: it is broken.",
            Refusal([.. zip[..end], .. locator, .. zip[end..]])
        );
    }

    [TestMethod]
    public void ADamagedRecordIsRefused()
    {
        var zip = Zip();
        zip[DirectoryAt(zip)] = (byte)'X';

        Assert.AreEqual("The zip's directory is damaged.", ReadRefusal(zip));
    }

    [TestMethod]
    public void ARecordRunningPastTheDirectoryIsCutOff()
    {
        var zip = Zip();
        BinaryPrimitives.WriteUInt16LittleEndian(zip.AsSpan(DirectoryAt(zip) + 28), 60_000);

        Assert.AreEqual("The zip's directory is cut off: it is broken.", ReadRefusal(zip));
    }

    [TestMethod]
    public void DataBeforeTheZipShiftsEveryOffset()
    {
        var zip = Zip();
        byte[] stub = [.. Enumerable.Repeat((byte)'S', 100), .. zip];

        using var stream = new MemoryStream(stub);
        var directory = ZipDirectory.Locate(stream);
        var entries = directory.Read(stream, TestContext.CancellationToken).ToList();
        using var plain = new MemoryStream(zip);
        var first = ZipDirectory.Locate(plain).Read(plain, TestContext.CancellationToken).First();

        Assert.AreEqual(100, directory.Shift);
        CollectionAssert.AreEqual(new[] { "a.txt", "b/c.txt" }, entries.Select(e => e.Name).ToArray());
        Assert.AreEqual(first.Locator + 100, entries[0].Locator);
    }

    [TestMethod]
    public async Task TheExtendedTimestampIsTheTimeKept()
    {
        var path = Path.Combine(_folder, "time.zip");
        var time = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        await using (var file = File.Create(path))
        await using (var writer = new ZipWriter(file))
        {
            await writer.AddFileAsync(new("odd.txt", time, new MemoryStream("x"u8.ToArray())), 0);
            writer.Finish();
        }

        using var stream = File.OpenRead(path);
        var entry = ZipDirectory.Locate(stream).Read(stream, TestContext.CancellationToken).Single();

        Assert.AreEqual(time.ToLocalTime(), entry.Time, "to the second, not DOS' 2 seconds");
        Assert.AreEqual(DateTimeKind.Unspecified, entry.Time!.Value.Kind);
    }

    private byte[] Zip() =>
        File.ReadAllBytes(TestArchives.Zip(_folder, $"{Guid.NewGuid():N}.zip", ("a.txt", "a"), ("b/c.txt", "c")));

    private static int EndAt(byte[] zip) => zip.AsSpan().LastIndexOf("PK\x05\x06"u8);

    private static int DirectoryAt(byte[] zip) => zip.AsSpan().IndexOf("PK\x01\x02"u8);

    private static byte[] PatchEnd(byte[] zip, int offset, ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(zip.AsSpan(EndAt(zip) + offset), value);
        return zip;
    }

    private static byte[] PatchEnd(byte[] zip, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(zip.AsSpan(EndAt(zip) + offset), value);
        return zip;
    }

    private static string Refusal(byte[] zip)
    {
        using var stream = new MemoryStream(zip);
        return Assert.Throws<ArchiveException>(() => ZipDirectory.Locate(stream)).Message;
    }

    private string ReadRefusal(byte[] zip)
    {
        using var stream = new MemoryStream(zip);
        var directory = ZipDirectory.Locate(stream);
        return Assert
            .Throws<ArchiveException>(() => directory.Read(stream, TestContext.CancellationToken).ToList())
            .Message;
    }
}
