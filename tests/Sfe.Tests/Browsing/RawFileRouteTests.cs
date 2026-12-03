using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Viewers;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// Files served as they are (<c>/api/files/raw</c>, links, animated pictures): ranges, names, caching, what is only
/// downloaded, the server's own files never served.
/// </summary>
[TestClass]
public sealed class RawFileRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        // Signed in as the server administrator the setup creates: every right.
        _client = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task PicturesSayWhetherTheyAreAnimated()
    {
        await File.WriteAllBytesAsync(
            _library.FullPath("Media/moving #1.gif"),
            ImageAnimationTests.Gif(frames: 2),
            Token
        );
        await File.WriteAllBytesAsync(_library.FullPath("Media/still.gif"), ImageAnimationTests.Gif(frames: 1), Token);

        Assert.IsTrue((await GetAsync<ImageAnimationInfo>($"{V1}/files/animated/Media/moving%20%231.gif")).Animated);
        Assert.IsFalse((await GetAsync<ImageAnimationInfo>($"{V1}/files/animated/Media/still.gif")).Animated);
        Assert.IsFalse((await GetAsync<ImageAnimationInfo>($"{V1}/files/animated/Media/photo.jpg")).Animated);
    }

    [TestMethod]
    public async Task RawFilesSupportRangeRequests()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/files/raw/Media/Holiday%202020.mp4");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 99);

        using var response = await _client.SendAsync(request, Token);

        Assert.AreEqual(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.AreEqual("video/mp4", response.Content.Headers.ContentType?.MediaType);
        Assert.HasCount(100, await response.Content.ReadAsByteArrayAsync(Token));
    }

    [TestMethod]
    public async Task RawFilesHandleSpecialCharacters()
    {
        using var response = await _client.GetAsync($"{V1}/files/raw/100%25_done%5B1%5D.txt?download=true", Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("100%_done[1].txt", response.Content.Headers.ContentDisposition?.FileNameStar);
    }

    [TestMethod]
    public async Task ImagesAreNotCachedByTheBrowser()
    {
        using var image = await _client.GetAsync($"{V1}/files/raw/Media/photo.jpg", Token);
        using var video = await _client.GetAsync($"{V1}/files/raw/Media/Episode%202.mkv", Token);

        Assert.IsTrue(image.Headers.CacheControl?.NoStore);
        Assert.IsNull(video.Headers.CacheControl);
    }

    [TestMethod]
    [DataRow("evil.html", "text/html")]
    [DataRow("evil.htm", "text/html")]
    [DataRow("evil.svg", "image/svg+xml")]
    [DataRow("evil.xml", "text/xml")]
    [DataRow("evil.xhtml", "application/xhtml+xml")]
    public async Task FilesThatCouldRunScriptsAreOnlyDownloaded(string name, string type)
    {
        File.WriteAllText(_library.FullPath(name), "<script>fetch('api/access/users')</script>");

        using var response = await _client.GetAsync($"{V1}/files/raw/{name}", Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(type, response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.AreEqual(
            Otools.Net.Sfe.Api.Security.ExposureChecks.SecurityHeaders.FilePolicy,
            string.Join(';', response.Headers.GetValues("Content-Security-Policy"))
        );
        Assert.AreEqual("nosniff", string.Join(',', response.Headers.GetValues("X-Content-Type-Options")));
    }

    [TestMethod]
    public async Task SharedLinksOfPagesAreOnlyDownloaded()
    {
        File.WriteAllText(_library.FullPath("evil.html"), "<script>alert(1)</script>");
        using var created = await _client.PostAsJsonAsync($"{V1}/files/links", new FileLinkRequest("evil.html"), Token);
        var link = (
            await created.Content.ReadFromJsonAsync<Otools.Net.Sfe.Api.Security.PlayerLinks.FileLink>(Json, Token)
        )!;

        using var visitor = ApiClients.Create(_factory);
        using var response = await visitor.GetAsync("/" + link.Url, Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.AreEqual(
            Otools.Net.Sfe.Api.Security.ExposureChecks.SecurityHeaders.FilePolicy,
            string.Join(';', response.Headers.GetValues("Content-Security-Policy"))
        );
    }

    [TestMethod]
    public async Task TheServersOwnFilesAreNeverServedThroughALink()
    {
        // A link in the library to the folder holding the keys (forged cookies), the database and the settings.
        var link = _library.FullPath("escape");
        if (!LinkFolder(link, _library.BasePath))
            Assert.Inconclusive("Cannot make a folder link here.");
        try
        {
            var key = Directory
                .GetFiles(Path.Combine(_library.BasePath, "keys"), "*.xml")
                .Select(Path.GetFileName)
                .First();
            File.WriteAllText(Path.Combine(_library.BasePath, "settings.json"), "{}");

            using var keyFile = await _client.GetAsync($"{V1}/files/raw/escape/keys/{key}", Token);
            using var database = await _client.GetAsync($"{V1}/files/raw/escape/index.db", Token);
            using var settings = await _client.GetAsync($"{V1}/files/raw/escape/settings.json", Token);
            using var shared = await _client.PostAsJsonAsync(
                $"{V1}/files/links",
                new FileLinkRequest("escape/index.db"),
                Token
            );
            // Links still work for the library's own content.
            using var media = await _client.GetAsync($"{V1}/files/raw/escape/Root/RFile1.txt", Token);

            Assert.AreEqual(HttpStatusCode.NotFound, keyFile.StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, database.StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, settings.StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, shared.StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, media.StatusCode);
        }
        finally
        {
            // Not through the link: it leads back to the library's own folder.
            Directory.Delete(link);
        }
    }

    private static bool LinkFolder(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            using var process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                }
            )!;
            process.WaitForExit();
            return process.ExitCode == 0;
        }

        try
        {
            Directory.CreateSymbolicLink(link, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [TestMethod]
    [DataRow($"{V1}/files/raw/Media/photo.jpg")]
    [DataRow($"{V1}/files/raw/Media/Episode%202.mkv")]
    [DataRow($"{V1}/files/raw/RFile1.txt")]
    public async Task MediaAndTextStillOpenInTheBrowser(string url)
    {
        using var response = await _client.GetAsync(url, Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsNull(response.Content.Headers.ContentDisposition);
        Assert.AreEqual(
            Otools.Net.Sfe.Api.Security.ExposureChecks.SecurityHeaders.FilePolicy,
            string.Join(';', response.Headers.GetValues("Content-Security-Policy"))
        );
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
