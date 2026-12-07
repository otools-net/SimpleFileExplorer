using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>
/// Audio files get their cover as thumbnail, else a picture of their waveform, cached like other thumbnails.
/// Inconclusive without ffmpeg (<c>SFE_TEST_FFMPEG</c> or PATH); without it, they get none.
/// </summary>
[TestClass]
public sealed class AudioThumbnailTests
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
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AnAudioFileShowsItsCoverFirst()
    {
        RequireFfmpeg();
        TestSamples.CopyTo("cover.mp3", _library.FullPath("Music/cover.mp3"));

        var thumbnail = await Thumbnails.GetAsync("Music/cover.mp3", Token);

        Assert.AreEqual(new PixelSize(160, 120), SizeOf(thumbnail), "the cover, at its own size");
    }

    [TestMethod]
    public async Task AnAudioFileWithoutCoverShowsItsWaveform()
    {
        RequireFfmpeg();
        TestSamples.CopyTo("tags-id3v24.mp3", _library.FullPath("Music/song.mp3"));
        TestSamples.CopyTo("sine-440hz-2s.wav", _library.FullPath("Music/tone.wav"));

        var song = await Thumbnails.GetAsync("Music/song.mp3", Token);
        var tone = await Thumbnails.GetAsync("Music/tone.wav", Token);

        Assert.AreEqual(new PixelSize(480, 480), SizeOf(song), "square, as wide as thumbnails");
        Assert.AreEqual(new PixelSize(480, 480), SizeOf(tone));
        var (red, green, blue) = await ColourAtAsync(tone!, 240, 240);
        Assert.IsTrue(blue > 200 && red < 180, $"the wave, light blue across the middle, not {red}/{green}/{blue}");
        (red, green, blue) = await ColourAtAsync(tone!, 240, 20);
        Assert.IsTrue(red < 60 && green < 60 && blue < 80, $"the dark ground above the wave, not {red}/{green}/{blue}");
    }

    [TestMethod]
    public async Task AFileThatIsntAudioGetsNoneAndIsRememberedAsSuch()
    {
        RequireFfmpeg();
        var file = _library.AddFile("Music/broken.mp3", 2000);

        Assert.IsNull(await Thumbnails.GetAsync("Music/broken.mp3", Token));
        Assert.AreEqual(0, new FileInfo(Thumbnails.GetCachePath(file)).Length, "cached as having none");
    }

    [TestMethod]
    public async Task WithoutFfmpegAnAudioFileGetsNone()
    {
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, settings =>
            settings["Sfe:Thumbnails:FfmpegPath"] = Path.Combine(_library.BasePath, "no-ffmpeg-here", "ffmpeg.exe")
        );
        var file = TestSamples.CopyTo("tags-id3v24.mp3", _library.FullPath("Music/song.mp3"));

        Assert.IsNull(await Thumbnails.GetAsync("Music/song.mp3", Token));
        Assert.IsFalse(File.Exists(Thumbnails.GetCachePath(file)), "nothing cached: a later ffmpeg makes it");
    }

    private void RequireFfmpeg()
    {
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of thumbnails.");
    }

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
