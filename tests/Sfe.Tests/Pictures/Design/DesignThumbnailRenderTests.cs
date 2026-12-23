using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures.Design;

/// <summary>
/// Design files get a thumbnail made by ffmpeg from the picture SFE takes out of them, and the viewer's picture
/// (PSD, AI, EPS). Inconclusive without ffmpeg (<c>SFE_TEST_FFMPEG</c> or PATH); the SVG test also without its
/// librsvg reader (many Windows builds: the Docker image's ffmpeg has it).
/// </summary>
[TestClass]
public sealed class DesignThumbnailRenderTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    private ThumbnailService Thumbnails => _services.Get<ThumbnailService>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library, settings =>
            settings["Sfe:Thumbnails:FfmpegPath"] = Environment.GetEnvironmentVariable("SFE_TEST_FFMPEG")
                is { Length: > 0 } path
                ? path
                : "ffmpeg"
        );
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of thumbnails.");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task APhotoshopDocumentShowsItsCompositeElseItsThumbnail()
    {
        Copy("poster.psd", "Design/poster.psd");
        Copy("gradient.psb", "Design/gradient.psb");
        Copy("no-composite.psd", "Design/old.psd");

        var poster = await Thumbnails.GetAsync("Design/poster.psd", Token);
        Assert.AreEqual(new PixelSize(64, 48), SizeOf(poster), "the composite, not the 160×120 thumbnail");
        var (red, _, blue) = await ColourAtAsync(poster!, 8, 8);
        Assert.IsTrue(red > 200 && blue < 60, $"red at the top left, not {red}/{blue}");
        Assert.AreEqual(new PixelSize(40, 30), SizeOf(await Thumbnails.GetAsync("Design/gradient.psb", Token)));
        Assert.AreEqual(new PixelSize(160, 120), SizeOf(await Thumbnails.GetAsync("Design/old.psd", Token)));
    }

    [TestMethod]
    public async Task IllustratorAndEpsFilesShowTheirPreview()
    {
        Copy("artwork.ai", "Design/artwork.ai");
        Copy("logo.eps", "Design/logo.eps");
        Copy("photo.eps", "Design/photo.eps");
        _library.AddFile("Design/empty.eps", 100);

        Assert.AreEqual(new PixelSize(160, 120), SizeOf(await Thumbnails.GetAsync("Design/artwork.ai", Token)));
        var logo = await Thumbnails.GetAsync("Design/logo.eps", Token);
        Assert.AreEqual(new PixelSize(64, 48), SizeOf(logo));
        var (_, green, _) = await ColourAtAsync(logo!, 56, 8);
        Assert.IsGreaterThan(200, green, "the TIFF preview's green quadrant, top right");
        Assert.AreEqual(new PixelSize(160, 120), SizeOf(await Thumbnails.GetAsync("Design/photo.eps", Token)));
        Assert.IsNull(await Thumbnails.GetAsync("Design/empty.eps", Token));
    }

    [TestMethod]
    public async Task TheViewerShowsTheServersPictureOfADesignFile()
    {
        var poster = Copy("poster.psd", "Design/poster.psd");
        var drawing = Copy("drawing.svg", "Design/drawing.svg");
        var pictures = _services.Get<ShownPictures>();

        Assert.AreEqual(new PixelSize(64, 48), SizeOf(await pictures.GetAsync(poster, Token)));
        Assert.IsNull(await pictures.GetAsync(drawing, Token), "SVG drawings are shown as text");
    }

    [TestMethod]
    public async Task AnSvgDrawingIsDrawnOnWhite()
    {
        if (!await _services.Get<FfmpegDecoders>().CanDrawSvgAsync())
            Assert.Inconclusive("This ffmpeg has no librsvg decoder: SVG drawings get no thumbnail.");
        Copy("drawing.svg", "Design/drawing.svg");

        var thumbnail = await Thumbnails.GetAsync("Design/drawing.svg", Token);

        Assert.AreEqual(new PixelSize(480, 240), SizeOf(thumbnail));
        var (red, green, blue) = await ColourAtAsync(thumbnail!, 470, 10);
        Assert.IsTrue(red > 230 && green > 230 && blue > 230, $"white background, not {red}/{green}/{blue}");
        (red, _, blue) = await ColourAtAsync(thumbnail!, 240, 200);
        Assert.IsTrue(blue > 200 && red < 60, "the sea");
    }

    [TestMethod]
    public async Task WithoutLibrsvgAnSvgGetsNoThumbnailAndNothingIsCached()
    {
        if (await _services.Get<FfmpegDecoders>().CanDrawSvgAsync())
            Assert.Inconclusive("This ffmpeg has a librsvg decoder.");
        var file = Copy("drawing.svg", "Design/drawing.svg");

        Assert.IsNull(await Thumbnails.GetAsync("Design/drawing.svg", Token));
        Assert.IsFalse(File.Exists(Thumbnails.GetCachePath(file)), "a later ffmpeg with librsvg makes it");
    }

    private string Copy(string sample, string path) => TestSamples.CopyFormatTo(sample, _library.FullPath(path));

    private static PixelSize? SizeOf(string? jpeg)
    {
        Assert.IsNotNull(jpeg);
        using var stream = File.OpenRead(jpeg);
        return MediaDimensions.ReadImageHeader(stream);
    }

    /// <summary>The colour of one pixel of a JPEG, decoded by ffmpeg.</summary>
    private async Task<(int Red, int Green, int Blue)> ColourAtAsync(string jpeg, int x, int y)
    {
        using var output = new MemoryStream();
        await _services
            .Get<Ffmpeg>()
            .RunAsync(
                ["-v", "error", "-i", jpeg, "-vf", $"crop=1:1:{x}:{y}", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                TimeSpan.FromSeconds(30),
                output,
                Token
            );
        var rgb = output.ToArray();
        Assert.HasCount(3, rgb);
        return (rgb[0], rgb[1], rgb[2]);
    }
}
