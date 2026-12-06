using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Pictures.Raw;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// The pictures shown for HEIC and RAW files, their thumbnails and their size in the index. RAW previews need no
/// ffmpeg; HEIC pictures do: those tests are inconclusive without it (<c>SFE_TEST_FFMPEG</c> or PATH).
/// </summary>
[TestClass]
public sealed class ShownPictureTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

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

    private ShownPictures Pictures => _services.Get<ShownPictures>();

    [TestMethod]
    public async Task ARawFileShowsItsPreviewTurnedByAnExifBlock()
    {
        var file = TestSamples.CopyFormatTo("preview.dng", _library.FullPath("Photos/raw.dng"));

        var shown = await Pictures.GetAsync(file, Token);

        Assert.IsNotNull(shown);
        var jpeg = await File.ReadAllBytesAsync(shown, Token);
        Assert.AreEqual(6, JpegOrientation.Read(jpeg));
        Assert.AreEqual(new PixelSize(120, 160), MediaDimensions.ReadImageHeader(new MemoryStream(jpeg)));
    }

    [TestMethod]
    public async Task APictureIsMadeOnceAndAgainWhenItsFileChanges()
    {
        var file = TestSamples.CopyFormatTo("preview.dng", _library.FullPath("Photos/raw.dng"));
        var first = (await Pictures.GetAsync(file, Token))!;
        var made = File.GetLastWriteTimeUtc(first);
        File.SetLastWriteTimeUtc(first, made.AddSeconds(1));

        Assert.AreEqual(first, await Pictures.GetAsync(file, Token));
        Assert.AreEqual(made.AddSeconds(1), File.GetLastWriteTimeUtc(first), "served from the cache");

        await File.WriteAllBytesAsync(file, RawFiles.Nef(RawFiles.Preview, orientation: 1), Token);
        File.SetLastWriteTimeUtc(file, made.AddMinutes(1));
        var again = (await Pictures.GetAsync(file, Token))!;

        CollectionAssert.AreEqual(
            RawFiles.Preview,
            await File.ReadAllBytesAsync(again, Token),
            "made again: upright now, so the preview as it is"
        );
    }

    [TestMethod]
    public async Task AFileWithoutPictureIsRememberedAsSuch()
    {
        var file = _library.FullPath("Photos/broken.nef");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllBytesAsync(file, new byte[512], Token);

        Assert.IsNull(await Pictures.GetAsync(file, Token));
        var cached = _services.Get<ThumbnailService>().GetShownPicturePath(file);
        Assert.AreEqual(0, new FileInfo(cached).Length, "an empty cache file: not tried again until it changes");
        Assert.IsNull(await Pictures.GetAsync(_library.FullPath("RFile1.txt"), Token), "not a HEIC or RAW file");
    }

    [TestMethod]
    public async Task TheSizesAreReadAtScanWithoutFfmpeg()
    {
        var dimensions = _services.Get<MediaDimensions>();
        var grid = TestSamples.CopyFormatTo("grid-rotated.heic", _library.FullPath("Photos/grid.heic"));
        var raw = TestSamples.CopyFormatTo("preview.dng", _library.FullPath("Photos/raw.dng"));
        var broken = _library.FullPath("Photos/broken.cr2");
        await File.WriteAllBytesAsync(broken, new byte[64], Token);

        Assert.AreEqual(new PixelSize(90, 120), (await dimensions.ReadAsync(grid, ItemKind.Image, Token))?.Size);
        Assert.AreEqual(new PixelSize(120, 160), (await dimensions.ReadAsync(raw, ItemKind.Image, Token))?.Size);
        Assert.AreEqual(PixelSize.Unknown, (await dimensions.ReadAsync(broken, ItemKind.Image, Token))?.Size);
    }

    [TestMethod]
    public async Task HeicPicturesAreDecodedPutTogetherAndTurned()
    {
        RequireFfmpeg();
        var grid = TestSamples.CopyFormatTo("grid-rotated.heic", _library.FullPath("Photos/grid.heic"));
        var still = TestSamples.CopyFormatTo("still.heic", _library.FullPath("Photos/still.heic"));

        Assert.AreEqual(new PixelSize(90, 120), await ShownSizeAsync(grid));
        Assert.AreEqual(new PixelSize(64, 48), await ShownSizeAsync(still));
    }

    [TestMethod]
    public async Task HeicAndRawFilesHaveThumbnails()
    {
        RequireFfmpeg();
        TestSamples.CopyFormatTo("grid-rotated.heic", _library.FullPath("Photos/grid.heic"));
        TestSamples.CopyFormatTo("preview.dng", _library.FullPath("Photos/raw.dng"));
        var thumbnails = _services.Get<ThumbnailService>();

        Assert.AreEqual(new PixelSize(90, 120), Size((await thumbnails.GetAsync("Photos/grid.heic", Token))!));
        Assert.AreEqual(new PixelSize(120, 160), Size((await thumbnails.GetAsync("Photos/raw.dng", Token))!));
    }

    [TestMethod]
    public async Task TheGridLooksAsFfmpegsOwnHeifReaderShowsIt()
    {
        RequireFfmpeg();
        var grid = TestSamples.CopyFormatTo("grid-rotated.heic", _library.FullPath("Photos/grid.heic"));
        var ffmpeg = _services.Get<Ffmpeg>();
        var source = _services.Get<PictureDecoding>().Open(grid)!;
        string[] output = ["-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "pipe:1"];

        using var ours = new MemoryStream();
        string[] decode = ["-loglevel", "error", .. source.Input, "-vf", source.FilterChain("null"), .. output];
        var (code, errors) = await ffmpeg.RunAsync(decode, TimeSpan.FromSeconds(30), ours, source.FeedAsync, Token);
        Assert.AreEqual(0, code, errors);
        using var theirs = new MemoryStream();
        await ffmpeg.RunAsync(["-loglevel", "error", "-i", grid, .. output], TimeSpan.FromSeconds(30), theirs, Token);
        if (theirs.Length != ours.Length)
            Assert.Inconclusive($"This ffmpeg ({await ffmpeg.GetVersionAsync()}) doesn't read HEIF grids itself.");

        Assert.AreEqual(90 * 120 * 3, ours.Length);
        var difference = ours.ToArray().Zip(theirs.ToArray()).Average(pair => Math.Abs(pair.First - pair.Second));
        Assert.IsLessThan(2.0, difference, "the same picture, turned the same way");
    }

    [TestMethod]
    public void TheCacheDeletesThePicturesMadeLongestAgoPastItsLimit()
    {
        var options = _services.Get<IOptionsMonitor<SfeOptions>>();
        var cache = new ShownPictureCache(options, NullLogger<ShownPictureCache>.Instance) { MaxBytes = 1000 };
        var start = DateTime.UtcNow.AddHours(-1);
        var files = Enumerable
            .Range(0, 3)
            .Select(i =>
            {
                var path = Path.Combine(cache.Folder, "ab", "cd", $"picture{i}.jpg");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, new byte[400]);
                File.SetLastWriteTimeUtc(path, start.AddMinutes(i));
                return path;
            })
            .ToList();

        cache.Added(0);

        Assert.IsFalse(File.Exists(files[0]), "the oldest");
        Assert.IsTrue(File.Exists(files[1]));
        Assert.IsTrue(File.Exists(files[2]));
    }

    private async Task<PixelSize> ShownSizeAsync(string file)
    {
        var shown = await Pictures.GetAsync(file, Token);
        Assert.IsNotNull(shown, file);
        return Size(shown);
    }

    private static PixelSize Size(string jpeg)
    {
        using var stream = File.OpenRead(jpeg);
        return MediaDimensions.ReadImageHeader(stream) ?? PixelSize.Unknown;
    }

    private void RequireFfmpeg()
    {
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of HEIC pictures.");
    }
}
