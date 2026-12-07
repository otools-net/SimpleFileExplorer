using System.Net;
using System.Text.Json;
using Otools.Net.Sfe.Core.Videos;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Videos;

/// <summary>A video's chapters and tracks (<see cref="VideoTracksParser"/>, <c>GET api/videos/tracks</c>).</summary>
[TestClass]
public sealed class VideoTrackTests : VideoTestBase
{
    private const string Film = """
        Input #0, matroska,webm, from 'film.mkv':
          Metadata:
            title           : The film itself
          Duration: 01:02:03.50, start: 0.000000, bitrate: 2000 kb/s
          Chapters:
            Chapter #0:0: start 0.000000, end 300.500000
              Metadata:
                title           : Opening
            Chapter #0:1: start 300.500000, end 3723.500000
          Stream #0:0(eng): Video: h264 (High), yuv420p(tv, bt709, progressive), 1920x1080, 23.98 fps (default)
            Metadata:
              title           : Pictures
          Stream #0:1(eng): Audio: ac3, 48000 Hz, 5.1(side), fltp, 384 kb/s (default)
            Metadata:
              title           : Surround
          Stream #0:2[0x1101](und): Audio: aac (LC), 48000 Hz, stereo, fltp
          Stream #0:3(fre): Subtitle: subrip (srt) (default) (forced)
            Metadata:
              title           : Français
          Stream #0:4(ger): Subtitle: hdmv_pgs_subtitle (pgssub), 1920x1080
          Stream #0:5: Attachment: ttf
            Metadata:
              filename        : font.ttf
              title           : Not a track
        """;

    [TestMethod]
    public void ChaptersAndTracksComeWithTheirNamesAndLanguages()
    {
        var tracks = VideoTracksParser.Parse(Film);
        Assert.AreEqual(3723.5, tracks.Duration!.Value, 0.01);
        CollectionAssert.AreEqual(
            new[] { new VideoChapter(0, 300.5, "Opening"), new VideoChapter(300.5, 3723.5, null) },
            tracks.Chapters.ToArray(),
            "The container's own title is no chapter's"
        );
        CollectionAssert.AreEqual(
            new[]
            {
                new AudioTrack(0, "ac3", "eng", "Surround", "5.1(side)", true),
                new AudioTrack(1, "aac", null, null, "stereo", false),
            },
            tracks.Audio.ToArray(),
            "A transport stream's id and an unknown language are read"
        );
        CollectionAssert.AreEqual(
            new[]
            {
                new SubtitleTrack(0, "subrip", "fre", "Français", true, true, true),
                new SubtitleTrack(1, "hdmv_pgs_subtitle", "ger", null, false, false, false),
            },
            tracks.Subtitles.ToArray(),
            "Pictures (Blu-ray) are not text"
        );
    }

    [TestMethod]
    public void WhatFfmpegSaysIsBounded()
    {
        var many = string.Join(
            "\n",
            Enumerable
                .Range(0, VideoTracksParser.MaxChapters + 10)
                .Select(i =>
                    $"    Chapter #0:{i}: start {i}.000000, end {i + 1}.000000\n      title : {new string('x', 500)}"
                )
        );
        var tracks = VideoTracksParser.Parse(many + "\n  Stream #0:0: Audio: aac, 48000 Hz");
        Assert.HasCount(VideoTracksParser.MaxChapters, tracks.Chapters);
        Assert.AreEqual(VideoTracksParser.MaxTitleLength, tracks.Chapters[0].Title!.Length);
        Assert.IsNull(tracks.Duration);
        Assert.HasCount(1, tracks.Audio);
        Assert.AreEqual(VideoTracks.None.Chapters.Count, VideoTracksParser.Parse("garbage").Chapters.Count);
    }

    [TestMethod]
    public async Task APlayerGetsAVideosTracksAndTheSubtitleFilesBesideIt()
    {
        await AddVideoAsync(TracksSample, "Films/film.mkv");
        Library.AddFile("Films/film.srt", 10);
        Library.AddFile("Films/other.srt", 10);
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);

        using var details = await GetJsonAsync(admin, $"{V1}/videos/tracks?path=Films/film.mkv");
        var root = details.RootElement;
        Assert.AreEqual(4, root.GetProperty("duration").GetDouble(), 0.1);
        var chapters = root.GetProperty("chapters").EnumerateArray().ToList();
        CollectionAssert.AreEqual(
            new[] { "Opening", "Ending" },
            chapters.Select(c => c.GetProperty("title").GetString()).ToArray()
        );
        Assert.AreEqual(2, chapters[1].GetProperty("start").GetDouble(), 0.01);
        var audio = root.GetProperty("audio").EnumerateArray().ToList();
        CollectionAssert.AreEqual(
            new[] { "eng:Original:True", "fre:Commentary:False" },
            audio
                .Select(a => $"{a.GetProperty("language")}:{a.GetProperty("title")}:{a.GetProperty("default")}")
                .ToArray()
        );
        var subtitle = root.GetProperty("subtitles").EnumerateArray().Single();
        Assert.IsTrue(subtitle.GetProperty("text").GetBoolean());
        Assert.AreEqual("English", subtitle.GetProperty("title").GetString());
        CollectionAssert.AreEqual(
            new[] { "Films/film.srt" },
            root.GetProperty("subtitleFiles").EnumerateArray().Select(f => f.GetString()).ToArray()
        );

        Library.AddFile("Films/notes.txt", 10);
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(admin, $"{V1}/videos/tracks?path=Films/notes.txt"));
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(admin, $"{V1}/videos/tracks?path=Films/gone.mkv"));
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(admin, $"{V1}/videos/tracks?path=../film.mkv"));
    }

    [TestMethod]
    public async Task TheSecondSoundTrackPlaysConvertedWhenAsked()
    {
        await AddVideoAsync(TracksSample, "Films/film.mkv");
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);

        foreach (var audio in new[] { 1, 7 })
        {
            using var response = await admin.GetAsync(
                $"{V1}/streaming/play?path=Films/film.mkv&audio={audio}&id=test",
                HttpCompletionOption.ResponseHeadersRead,
                TestContext.CancellationToken
            );
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"audio={audio}");
            await using var body = await response.Content.ReadAsStreamAsync(TestContext.CancellationToken);
            var head = new byte[8];
            await body.ReadExactlyAsync(head, TestContext.CancellationToken);
            Assert.AreEqual(
                "ftyp",
                System.Text.Encoding.ASCII.GetString(head, 4, 4),
                "A track that isn't there plays the first"
            );
        }
    }

    [TestMethod]
    public async Task WithoutFfmpegAVideoHasNoTracksButItsSubtitleFiles()
    {
        Library.AddFile("Films/film.mkv", 100);
        Library.AddFile("Films/film.vtt", 10);
        var factory = Factory(withFfmpeg: false);
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        using var details = await GetJsonAsync(admin, $"{V1}/videos/tracks?path=Films/film.mkv");
        var root = details.RootElement;
        Assert.AreEqual(JsonValueKind.Null, root.GetProperty("duration").ValueKind);
        Assert.AreEqual(0, root.GetProperty("chapters").GetArrayLength());
        Assert.AreEqual(0, root.GetProperty("audio").GetArrayLength());
        Assert.AreEqual("Films/film.vtt", root.GetProperty("subtitleFiles")[0].GetString());

        var visitor = ApiClients.Create(factory);
        Assert.AreEqual(
            HttpStatusCode.Unauthorized,
            await StatusAsync(visitor, $"{V1}/videos/tracks?path=Films/film.mkv")
        );
    }
}
