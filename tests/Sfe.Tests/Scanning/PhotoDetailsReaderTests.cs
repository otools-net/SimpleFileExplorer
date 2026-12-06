using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// What <see cref="PhotoDetailsReader"/> finds in the committed samples (tests/samples/photos, made from the
/// specifications by make-photos.mjs, so every value is known), and how it stays within its bounds.
/// </summary>
[TestClass]
public sealed class PhotoDetailsReaderTests
{
    /// <summary>
    /// A zone without summer time, far from the samples' own offsets: what comes from it is easy to tell.
    /// </summary>
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone(
        "Test+05",
        TimeSpan.FromHours(5),
        "Test+05",
        "Test+05"
    );

    private static PhotoDetailsReader Reader() => new(NullLogger<PhotoDetailsReader>.Instance) { Zone = Zone };

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ReadsExifGpsAndXmpFromAJpeg()
    {
        var details = Reader().Read(TestSamples.PhotoOf("exif-gps-xmp.jpg"))!;

        Assert.AreEqual(new DateTime(2024, 7, 14, 10, 30, 15), details.TakenAt);
        Assert.AreEqual(TimeSpan.FromHours(1), details.TakenAtOffset);
        Assert.AreEqual("SFE Optics", details.CameraMake);
        Assert.AreEqual("Test X100", details.CameraModel);
        Assert.AreEqual("SFE 35mm F2", details.Lens);
        Assert.AreEqual(1.0 / 250, details.ExposureSeconds!.Value, 1e-9);
        Assert.AreEqual(2.8, details.FNumber!.Value, 1e-9);
        Assert.AreEqual(3200, details.Iso);
        Assert.AreEqual(35, details.FocalLength!.Value, 1e-9);
        Assert.AreEqual(38.714, details.Latitude!.Value, 1e-6);
        Assert.AreEqual(-9.139333, details.Longitude!.Value, 1e-6);
        Assert.AreEqual("Tram in Lisbon", details.Title);
        CollectionAssert.AreEqual((string[])["tram", "Lisbon", "summer"], details.Keywords.ToArray());
        Assert.AreEqual(4, details.Rating);
    }

    [TestMethod]
    public void KeepsALocalTimeWithoutOffsetAndReadsIptcAndTheWindowsRating()
    {
        var details = Reader().Read(TestSamples.PhotoOf("exif-local-iptc.jpg"))!;

        // EXIF's date wins over IPTC's (15:30 +01:00), and says nothing of the offset.
        Assert.AreEqual(new DateTime(2023, 1, 2, 14, 5, 9), details.TakenAt);
        Assert.IsNull(details.TakenAtOffset);
        Assert.AreEqual("SFE Phones", details.CameraMake);
        Assert.AreEqual("Pocket 2", details.CameraModel);
        Assert.AreEqual("Harbour at dusk", details.Title);
        CollectionAssert.AreEqual((string[])["harbour", "boats"], details.Keywords.ToArray());
        Assert.AreEqual(2, details.Rating);
        Assert.IsNull(details.Latitude);
        Assert.IsNull(details.Iso);
    }

    [TestMethod]
    public void ReadsAppleKeysOfAQuickTimeMovieOnTheServersClock()
    {
        var details = Reader().Read(TestSamples.PhotoOf("quicktime-keys.mov"))!;

        // 2024-07-14T10:30:15+02:00 is 08:30:15 UTC: shown at +05:00.
        Assert.AreEqual(new DateTime(2024, 7, 14, 13, 30, 15), details.TakenAt);
        Assert.AreEqual(TimeSpan.FromHours(5), details.TakenAtOffset);
        Assert.AreEqual("SFE Phones", details.CameraMake);
        Assert.AreEqual("Pocket 2", details.CameraModel);
        Assert.AreEqual(38.714, details.Latitude!.Value, 1e-6);
        Assert.AreEqual(-9.1393, details.Longitude!.Value, 1e-6);
    }

    [TestMethod]
    public void ReadsTheMovieHeadersUtcCreationTime()
    {
        var details = Reader().Read(TestSamples.PathOf("testsrc-1s-created.mov"))!;

        Assert.AreEqual(new DateTime(2024, 7, 14, 13, 30, 15), details.TakenAt);
        Assert.AreEqual(TimeSpan.FromHours(5), details.TakenAtOffset);
        Assert.IsNull(details.CameraModel);
    }

    [TestMethod]
    public void APictureWithoutMetadataHasNoDetails()
    {
        Assert.AreSame(PhotoDetails.None, Reader().Read(TestSamples.PathOf("testsrc-160x120.jpg")));
        Assert.AreSame(PhotoDetails.None, Reader().Read(TestSamples.PathOf("testsrc-64x48-still.png")));
    }

    [TestMethod]
    public void AFileItCannotUnderstandHasNoDetails()
    {
        using var folder = new TempFolder();
        var text = folder.Write("notes.jpg", "not a picture"u8.ToArray());
        var truncated = folder.Write("cut.jpg", File.ReadAllBytes(TestSamples.PhotoOf("exif-gps-xmp.jpg"))[..300]);

        Assert.AreSame(PhotoDetails.None, Reader().Read(text));
        Assert.IsNotNull(Reader().Read(truncated));
    }

    [TestMethod]
    public void AFileThatCannotBeOpenedIsTriedAgainLater()
    {
        using var folder = new TempFolder();

        Assert.IsNull(Reader().Read(Path.Combine(folder.Path, "gone.jpg")));
    }

    [TestMethod]
    public void StopsReadingPastItsByteLimit()
    {
        using var folder = new TempFolder();
        // A JPEG whose metadata segments go on and on before the picture: 40 segments of 64 kB.
        var segment = new byte[65_535 + 2];
        segment[0] = 0xFF;
        segment[1] = 0xE1;
        segment[2] = 0xFF;
        segment[3] = 0xFF;
        var file = folder.Write("endless.jpg", [0xFF, 0xD8, .. Enumerable.Repeat(segment, 40).SelectMany(s => s)]);
        var reader = new PhotoDetailsReader(NullLogger<PhotoDetailsReader>.Instance) { MaxBytes = 256 << 10 };

        Assert.AreSame(PhotoDetails.None, reader.Read(file));
    }

    [TestMethod]
    public void StopsReadingPastItsTime()
    {
        var reader = new PhotoDetailsReader(NullLogger<PhotoDetailsReader>.Instance) { Timeout = TimeSpan.Zero };

        // Environment.TickCount64 moves in steps of ~15 ms on Windows: wait for the deadline to be behind.
        Thread.Sleep(50);
        Assert.AreSame(PhotoDetails.None, reader.Read(TestSamples.PhotoOf("exif-gps-xmp.jpg")));
    }

    [TestMethod]
    public void TheBoundedStreamCountsWhatIsReadNotWhatIsSkipped()
    {
        using var inner = new MemoryStream(new byte[1000]);
        using var bounded = new BoundedReadStream(inner, maxBytes: 100, deadline: long.MaxValue);
        var buffer = new byte[60];

        bounded.Position = 900;
        Assert.AreEqual(60, bounded.Read(buffer));
        bounded.Position = 0;
        Assert.AreEqual(40, bounded.Read(buffer));
        Assert.ThrowsExactly<PhotoReadLimitException>(() => bounded.Read(buffer));
    }

    /// <summary>A folder of the test's own, deleted after it.</summary>
    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("sfe-photo-details-").FullName;

        public string Write(string name, byte[] content)
        {
            var file = System.IO.Path.Combine(Path, name);
            File.WriteAllBytes(file, content);
            return file;
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
