using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Pictures.Design;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures.Design;

/// <summary>
/// What SFE reads of Photoshop documents: the composite picture's pixels (sampled when large), the thumbnail
/// resource when the composite can't be drawn, nothing from a file that isn't one. No ffmpeg needed.
/// </summary>
[TestClass]
public sealed class PhotoshopDocumentTests
{
    private TestLibrary _library = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup() => _library.Dispose();

    [TestMethod]
    public async Task TheCompositeOfARgbDocumentIsItsColorChannelsWithoutAlpha()
    {
        var (document, pixels) = await CompositeAsync(TestSamples.FormatOf("poster.psd"));

        Assert.AreEqual("rgb24", document.Composite!.PixelFormat);
        Assert.AreEqual(new PixelSize(64, 48), document.Composite.Size);
        Assert.AreEqual(64 * 48 * 3, pixels.Length, "the alpha channel is left out");
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0 }, Pixel(pixels, 64, 0, 0), "red, top left");
        CollectionAssert.AreEqual(new byte[] { 0, 255, 0 }, Pixel(pixels, 64, 63, 0), "green, top right");
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255 }, Pixel(pixels, 64, 0, 47), "blue, bottom left");
        CollectionAssert.AreEqual(new byte[] { 255, 255, 255 }, Pixel(pixels, 64, 63, 47), "white, bottom right");
        Assert.IsNotNull(document.Resources.Thumbnail, "its thumbnail is read too");
    }

    [TestMethod]
    public async Task ALargeDocumentIsReadAndSixteenBitsGiveTheirHighByte()
    {
        var (document, pixels) = await CompositeAsync(TestSamples.FormatOf("gradient.psb"));

        Assert.IsTrue(document.Header.IsLarge);
        Assert.AreEqual("gray", document.Composite!.PixelFormat);
        Assert.AreEqual(40 * 30, pixels.Length);
        Assert.AreEqual(0, pixels[0]);
        Assert.AreEqual(255, pixels[39]);
    }

    [TestMethod]
    public void ADocumentSavedWithoutARealCompositeHasOnlyItsThumbnail()
    {
        var document = Read(TestSamples.FormatOf("no-composite.psd"));

        Assert.IsNull(document!.Composite);
        Assert.AreEqual(false, document.Resources.HasRealComposite);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(TestSamples.PathOf("testsrc-160x120.jpg")),
            document.Resources.Thumbnail
        );
    }

    [TestMethod]
    public async Task CmykIsTurnedIntoRgbFromItsInvertedInks()
    {
        // Stored inverted: 255 is no ink. Full cyan (0), no magenta, no yellow, no black: cyan on screen.
        var file = Write("cmyk.psd", PsdFiles.Filled(PsdFiles.Cmyk, 4, 2, [0, 255, 255, 255]));

        var (_, pixels) = await CompositeAsync(file);

        CollectionAssert.AreEqual(new byte[] { 0, 255, 255 }, Pixel(pixels, 4, 3, 1));
    }

    [TestMethod]
    public async Task IndexedColorsComeFromTheDocumentsPalette()
    {
        var palette = new byte[768];
        (palette[7], palette[256 + 7], palette[512 + 7]) = (10, 20, 30);
        var file = Write("indexed.psd", PsdFiles.Filled(PsdFiles.Indexed, 3, 3, [7], colorModeData: palette));

        var (document, pixels) = await CompositeAsync(file);

        Assert.AreEqual("rgb24", document.Composite!.PixelFormat);
        CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, Pixel(pixels, 3, 2, 2));
    }

    [TestMethod]
    public void ModesAndCompressionsSfeDoesntDrawFallBackToTheThumbnail()
    {
        var thumbnail = PsdFiles.ThumbnailResource([0xFF, 0xD8, 0xFF, 0xD9]);
        var lab = Write("lab.psd", PsdFiles.Filled(PsdFiles.Lab, 2, 2, [1, 2, 3], resources: thumbnail));
        var zip = Write(
            "zip.psd",
            PsdFiles.Filled(PsdFiles.Rgb, 2, 2, [1, 2, 3], resources: thumbnail, compression: 2)
        );
        var noPalette = Write("indexed.psd", PsdFiles.Filled(PsdFiles.Indexed, 2, 2, [1], resources: thumbnail));

        foreach (var file in new[] { lab, zip, noPalette })
        {
            var document = Read(file)!;
            Assert.IsNull(document.Composite, file);
            Assert.IsNotNull(document.Resources.Thumbnail, file);
        }
    }

    [TestMethod]
    public async Task ADocumentLargerThanTheLargestSideIsSampled()
    {
        var file = Write("wide.psd", PsdFiles.Filled(PsdFiles.Grayscale, 8193, 3, [200]));

        var (document, pixels) = await CompositeAsync(file);

        Assert.AreEqual(new PixelSize(2731, 1), document.Composite!.Size, "every third row and column");
        Assert.AreEqual(new PixelSize(8193, 3), document.Composite.Shown);
        Assert.AreEqual(2731, pixels.Length);
        Assert.IsTrue(pixels.All(pixel => pixel == 200));
    }

    [TestMethod]
    public void FilesThatArentDocumentsOrAreCutShortGiveNothing()
    {
        var full = PsdFiles.Filled(PsdFiles.Rgb, 4, 4, [1, 2, 3]);
        Assert.IsNull(Read(Write("text.psd", "not a document"u8.ToArray())));
        Assert.ThrowsExactly<FormatException>(() => Read(Write("cut.psd", full[..^10])));
        var huge = (byte[])full.Clone();
        huge[14] = 0x7F; // a height of two billion rows
        Assert.IsNull(Read(Write("huge.psd", huge)), "beyond the format's 30 000 rows");
    }

    [TestMethod]
    public void PackBitsNeverWritesPastTheRow()
    {
        var row = new byte[4];

        PackBits.Decode([0xFD, 9, 2, 1, 2, 3], row); // a run of 4, then a literal that doesn't fit
        CollectionAssert.AreEqual(new byte[] { 9, 9, 9, 9 }, row);

        PackBits.Decode([5, 1, 2], row); // a literal of 6 bytes with only 2 there
        CollectionAssert.AreEqual(new byte[] { 1, 2, 0, 0 }, row);
    }

    private string Write(string name, byte[] bytes)
    {
        var path = _library.FullPath(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static PsdDocument? Read(string file)
    {
        using var stream = File.OpenRead(file);
        return PsdDocument.Read(stream, file);
    }

    private async Task<(PsdDocument Document, byte[] Pixels)> CompositeAsync(string file)
    {
        var document = Read(file);
        Assert.IsNotNull(document?.Composite);
        using var output = new MemoryStream();
        await document.Composite.WriteAsync(output, TestContext.CancellationToken);
        return (document, output.ToArray());
    }

    private static byte[] Pixel(byte[] pixels, int width, int x, int y) =>
        pixels.AsSpan(((y * width) + x) * 3, 3).ToArray();
}
