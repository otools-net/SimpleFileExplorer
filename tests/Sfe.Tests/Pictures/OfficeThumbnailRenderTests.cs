using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// Office documents get the thumbnail they hold, made by ffmpeg from it like a picture's; a document without one gets
/// none. Inconclusive without ffmpeg (<c>SFE_TEST_FFMPEG</c> or PATH).
/// </summary>
[TestClass]
public sealed class OfficeThumbnailRenderTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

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
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task OfficeDocumentsHaveTheThumbnailTheyHold()
    {
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of thumbnails.");
        TestSamples.CopyFormatTo("report.docx", _library.FullPath("Documents/report.docx"));
        TestSamples.CopyFormatTo("letter.odt", _library.FullPath("Documents/letter.odt"));
        _library.AddFile("Documents/empty.docx", 100);
        var thumbnails = _services.Get<ThumbnailService>();
        var token = TestContext.CancellationToken;

        Assert.AreEqual(new PixelSize(160, 120), SizeOf(await thumbnails.GetAsync("Documents/report.docx", token)));
        Assert.AreEqual(new PixelSize(64, 48), SizeOf(await thumbnails.GetAsync("Documents/letter.odt", token)));
        Assert.IsNull(await thumbnails.GetAsync("Documents/empty.docx", token));
    }

    private static PixelSize? SizeOf(string? jpeg)
    {
        Assert.IsNotNull(jpeg);
        using var stream = File.OpenRead(jpeg);
        return MediaDimensions.ReadImageHeader(stream);
    }
}
