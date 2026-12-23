using System.Net;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Videos;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Videos;

/// <summary>
/// Subtitle tracks taken out of videos as WebVTT (<see cref="SubtitleExtractor"/>, <c>videos/subtitles</c>).
/// </summary>
[TestClass]
public sealed class VideoSubtitleTests : VideoTestBase
{
    private string CacheFolder => Path.Combine(Library.ThumbnailPath, SubtitleExtractor.FolderName);

    [TestMethod]
    public async Task ATextTrackComesAsWebVttAndIsKeptUntilTheVideoChanges()
    {
        await AddVideoAsync(TracksSample, "Films/film.mkv");
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);

        using (
            var response = await admin.GetAsync(
                $"{V1}/videos/subtitles?path=Films/film.mkv&track=0",
                TestContext.CancellationToken
            )
        )
        {
            var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, text);
            Assert.AreEqual("text/vtt", response.Content.Headers.ContentType?.MediaType);
            StringAssert.StartsWith(text, "WEBVTT");
            // The cue is at 0.5 s in the file; ffmpeg counts from the file's start, which some builds put at
            // -0.023 s (the sample's AAC priming): the cue then comes at 0.523, as the frames of its own streams.
            StringAssert.Matches(text, new Regex(@"00:00\.5[0-4]\d --> 00:01\.5[0-4]\d"));
            StringAssert.Contains(text, "Hello <i>there</i>");
        }

        var kept = Directory.GetFiles(CacheFolder, "*.vtt", SearchOption.AllDirectories).Single();
        await File.WriteAllTextAsync(
            kept,
            "WEBVTT\n\n00:01.000 --> 00:02.000\nFrom the cache\n",
            TestContext.CancellationToken
        );
        using (var cached = await GetTextAsync(admin, "Films/film.mkv", 0))
        {
            StringAssert.Contains(
                await cached.Content.ReadAsStringAsync(TestContext.CancellationToken),
                "From the cache"
            );
        }

        File.SetLastWriteTimeUtc(Library.FullPath("Films/film.mkv"), DateTime.UtcNow.AddMinutes(-5));
        using (var changed = await GetTextAsync(admin, "Films/film.mkv", 0))
            StringAssert.Contains(await changed.Content.ReadAsStringAsync(TestContext.CancellationToken), "Hello");
        Assert.AreNotEqual(
            kept,
            Directory.GetFiles(CacheFolder, "*.vtt", SearchOption.AllDirectories).Single(),
            "A changed video gets a new file; the old one is gone"
        );

        Assert.AreEqual(
            HttpStatusCode.NotFound,
            await StatusAsync(admin, $"{V1}/videos/subtitles?path=Films/film.mkv&track=1")
        );
        Assert.AreEqual(
            HttpStatusCode.NotFound,
            await StatusAsync(admin, $"{V1}/videos/subtitles?path=Films/film.mkv&track=-1")
        );
    }

    [TestMethod]
    public async Task WithoutFfmpegOrTheRightThereAreNoSubtitles()
    {
        Library.AddFile("Films/film.mkv", 100);
        var factory = Factory(withFfmpeg: false);
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        Assert.AreEqual(
            HttpStatusCode.NotFound,
            await StatusAsync(admin, $"{V1}/videos/subtitles?path=Films/film.mkv&track=0")
        );

        var visitor = ApiClients.Create(factory);
        Assert.AreEqual(
            HttpStatusCode.Unauthorized,
            await StatusAsync(visitor, $"{V1}/videos/subtitles?path=Films/film.mkv&track=0")
        );
    }

    private async Task<HttpResponseMessage> GetTextAsync(HttpClient client, string path, int track)
    {
        var response = await client.GetAsync(
            $"{V1}/videos/subtitles?path={path}&track={track}",
            TestContext.CancellationToken
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return response;
    }
}
