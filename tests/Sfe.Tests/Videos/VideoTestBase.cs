using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Videos;

/// <summary>
/// A test library and its server for the routes of videos (tracks, subtitles, markers). The tests running ffmpeg need
/// it: set <c>SFE_TEST_FFMPEG</c> to its path, or put it on PATH; they are inconclusive without it.
/// </summary>
public abstract class VideoTestBase
{
    /// <summary>ffmpeg as the tests find it.</summary>
    protected static readonly string FfmpegPath = Environment.GetEnvironmentVariable("SFE_TEST_FFMPEG")
        is { Length: > 0 } path
        ? path
        : "ffmpeg";

    /// <summary>The sample with two sound tracks, English subtitles and two chapters (tests/samples/media).</summary>
    protected const string TracksSample = "tracks-4s-chapters.mkv";

    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void InitializeLibrary() => Library = new TestLibrary();

    [TestCleanup]
    public void CleanupLibrary()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        Library.Dispose();
    }

    /// <summary>
    /// The server of the library, with ffmpeg unless <paramref name="withFfmpeg"/> is false, and the settings
    /// <paramref name="configure"/> sets.
    /// </summary>
    protected WebApplicationFactory<Program> Factory(
        bool withFfmpeg = true,
        Action<IDictionary<string, string?>>? configure = null
    )
    {
        var ffmpeg = withFfmpeg ? FfmpegPath : Path.Combine(Library.BasePath, "no-ffmpeg", "ffmpeg.exe");
        var factory = ApiClients.CreateFactory(Library, settings =>
        {
            settings["Sfe:Thumbnails:FfmpegPath"] = ffmpeg;
            configure?.Invoke(settings);
        });
        _disposables.Add(factory);
        return factory;
    }

    /// <summary>
    /// The sample <paramref name="sample"/> at <paramref name="relativePath"/>, once ffmpeg is known to be there
    /// (inconclusive otherwise).
    /// </summary>
    protected async Task AddVideoAsync(string sample, string relativePath)
    {
        await RequireFfmpegAsync();
        TestSamples.CopyTo(sample, Library.FullPath(relativePath));
    }

    /// <summary>Inconclusive when the tests find no ffmpeg.</summary>
    protected async Task RequireFfmpegAsync()
    {
        var start = new ProcessStartInfo(FfmpegPath, "-hide_banner -version")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        try
        {
            using var process = Process.Start(start)!;
            await process.StandardOutput.ReadToEndAsync(TestContext.CancellationToken);
            await process.WaitForExitAsync(TestContext.CancellationToken);
        }
        catch (Win32Exception)
        {
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the tests of videos.");
        }
    }

    protected async Task<JsonDocument> GetJsonAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, TestContext.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{url}: {text}");
        return JsonDocument.Parse(text);
    }

    protected async Task<HttpStatusCode> StatusAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, TestContext.CancellationToken);
        return response.StatusCode;
    }
}
