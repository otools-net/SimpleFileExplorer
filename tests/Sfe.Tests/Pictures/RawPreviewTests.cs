using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Pictures.Raw;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// The JPEG previews of RAW files: the committed DNG (made by make-formats.mjs) and files laid out as Canon, Nikon and
/// Fujifilm cameras write them (<see cref="RawFiles"/>); the largest picture a browser shows wins, the sensor's
/// lossless JPEG never; reads are bounded and a malformed file has no preview.
/// </summary>
[TestClass]
public sealed class RawPreviewTests
{
    private readonly RawPreviews _previews = new(NullLogger<RawPreviews>.Instance);

    [TestMethod]
    public void ADngShowsItsFullSizePreviewTurnedAsTheCameraSays()
    {
        var file = TestSamples.FormatOf("preview.dng");

        var preview = _previews.Find(file)!;

        Assert.AreEqual(160, preview.Width);
        Assert.AreEqual(120, preview.Height);
        Assert.AreEqual(6, preview.Orientation);
        Assert.AreEqual(new PixelSize(120, 160), preview.Shown);
        CollectionAssert.AreEqual(RawFiles.Preview, _previews.Read(file, preview));
    }

    [TestMethod]
    public void ACr2ShowsItsStripJpegNotTheThumbnailNorTheSensorData()
    {
        var preview = Find(RawFiles.Cr2(RawFiles.Preview, orientation: 8), ".cr2")!;

        Assert.AreEqual(160, preview.Width, "the 160×120 preview, which is the same size as the thumbnail here");
        Assert.AreEqual(8, preview.Orientation);

        var larger = Find(RawFiles.Cr2(RawFiles.Baseline(5472, 3648), orientation: 1), ".cr2")!;
        Assert.AreEqual(5472, larger.Width, "the lossless 6000×4000 sensor data is never shown");
        Assert.AreEqual(new PixelSize(5472, 3648), larger.Shown);
    }

    [TestMethod]
    public void ANefShowsTheJpegOfItsSubIfd()
    {
        var bytes = RawFiles.Nef(RawFiles.Preview, orientation: 3);

        var preview = Find(bytes, ".nef")!;

        Assert.AreEqual(160, preview.Width);
        Assert.AreEqual(3, preview.Orientation);
        Assert.AreEqual(new PixelSize(160, 120), preview.Shown, "upside down keeps the sides");
    }

    [TestMethod]
    public void ARafTakesTheOrientationOfItsJpeg()
    {
        var preview = Find(RawFiles.Raf(RawFiles.Preview, orientation: 8), ".raf")!;

        Assert.AreEqual(100, preview.Offset);
        Assert.AreEqual(8, preview.Orientation);
        Assert.AreEqual(new PixelSize(120, 160), preview.Shown);
    }

    [TestMethod]
    public void ACr3ShowsTheLargestFirstSampleOfItsTracks()
    {
        var preview = Find(RawFiles.Cr3(RawFiles.Baseline(6000, 4000), orientation: 3), ".cr3")!;

        Assert.AreEqual(6000, preview.Width, "the full-size JPEG of the second track, not the 1620×1080 one");
        Assert.AreEqual(3, preview.Orientation, "from CMT1");
    }

    [TestMethod]
    public void MalformedFilesHaveNoPreview()
    {
        Assert.IsNull(Find(new byte[64], ".cr2"));
        Assert.IsNull(Find([0x49, 0x49, 0x2A, 0, 0xFF, 0xFF, 0xFF, 0x7F], ".nef"));
        Assert.IsNull(Find([.. "FUJIFILMCCD-RAW "u8, .. new byte[20]], ".raf"));
        Assert.IsNull(Find(new byte[64], ".cr3"));
        var dng = File.ReadAllBytes(TestSamples.FormatOf("preview.dng"));
        Assert.IsNull(Find(dng[..^100], ".dng"), "the preview cut short is past the end");
    }

    [TestMethod]
    public void APreviewPointingPastTheFileOrBeyondTheLimitIsNotRead()
    {
        var raf = RawFiles.Raf(RawFiles.Preview, orientation: 1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(raf.AsSpan(88), uint.MaxValue);
        Assert.IsNull(Find(raf, ".raf"));

        var limited = new RawPreviews(NullLogger<RawPreviews>.Instance) { MaxPreviewBytes = 1000 };
        var dng = File.ReadAllBytes(TestSamples.FormatOf("preview.dng"));
        Assert.IsNull(limited.Find(new MemoryStream(dng), ".dng", "preview.dng"), "a 5.9 kB preview over a 1 kB limit");
    }

    [TestMethod]
    public void FindingThePreviewReadsNoMoreThanItsBound()
    {
        var bounded = new RawPreviews(NullLogger<RawPreviews>.Instance) { MaxMetadataBytes = 64 };
        var dng = File.ReadAllBytes(TestSamples.FormatOf("preview.dng"));

        Assert.IsNull(bounded.Find(new MemoryStream(dng), ".dng", "preview.dng"));
    }

    [TestMethod]
    public void TheOrientationReplacesThePreviewsOwnExif()
    {
        var turned = JpegOrientation.Apply(RawFiles.Preview, 6);
        Assert.AreEqual(6, JpegOrientation.Read(turned));
        Assert.AreEqual(new PixelSize(120, 160), MediaDimensions.ReadImageHeader(new MemoryStream(turned)));

        var again = JpegOrientation.Apply(turned, 3);
        Assert.AreEqual(3, JpegOrientation.Read(again));
        Assert.AreEqual(turned.Length, again.Length, "one EXIF block, replaced");

        var upright = JpegOrientation.Apply(turned, 1);
        CollectionAssert.AreEqual(RawFiles.Preview, upright, "no EXIF block left: the JPEG as it was");
        Assert.ThrowsExactly<FormatException>(() => JpegOrientation.Apply([0xFF, 0xD8, 0xFF, 0xE1, 0xFF], 6));
    }

    private RawPreview? Find(byte[] bytes, string extension) =>
        _previews.Find(new MemoryStream(bytes), extension, "test" + extension);
}
