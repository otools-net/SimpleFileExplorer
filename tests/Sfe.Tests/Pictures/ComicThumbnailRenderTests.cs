using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.ArchiveFiles;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// Comic books get their first page as their thumbnail, made by ffmpeg like a picture's; one without a page gets none.
/// Inconclusive without ffmpeg (<c>SFE_TEST_FFMPEG</c> or PATH).
/// </summary>
[TestClass]
public sealed class ComicThumbnailRenderTests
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
    public async Task ComicsHaveTheirFirstPageAsThumbnail()
    {
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of thumbnails.");
        File.Copy(TestSamples.ArchiveOf("comic.cbz"), _library.FullPath("Media/Zip.cbz"));
        File.Copy(TestSamples.ArchiveOf("comic.cb7"), _library.FullPath("Media/Seven.cb7"));
        File.Copy(TestSamples.ThirdPartyOf("sharpcompress/Rar5.rar"), _library.FullPath("Media/Rar.cbr"));
        TestArchives.Zip(_library.Root, "Media/Texts.cbz", ("notes.txt", "no pictures"));
        var thumbnails = _services.Get<ThumbnailService>();
        var token = TestContext.CancellationToken;

        Assert.AreEqual(new PixelSize(60, 90), SizeOf(await thumbnails.GetAsync("Media/Zip.cbz", token)));
        Assert.AreEqual(new PixelSize(60, 90), SizeOf(await thumbnails.GetAsync("Media/Seven.cb7", token)));
        Assert.IsNotNull(SizeOf(await thumbnails.GetAsync("Media/Rar.cbr", token)));
        Assert.IsNull(await thumbnails.GetAsync("Media/Texts.cbz", token));
    }

    private static PixelSize? SizeOf(string? jpeg)
    {
        Assert.IsNotNull(jpeg);
        using var stream = File.OpenRead(jpeg);
        return MediaDimensions.ReadImageHeader(stream);
    }
}
