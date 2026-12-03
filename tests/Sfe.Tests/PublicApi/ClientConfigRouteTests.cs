using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.PublicApi;

/// <summary>The client's configuration (<c>/api/config</c>) and the settings that change it, through HTTP.</summary>
[TestClass]
public sealed class ClientConfigRouteTests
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
    public async Task ConfigDescribesTheLibrary()
    {
        var config = await GetAsync<ClientConfig>($"{V1}/config");

        Assert.AreEqual("Root", config.RootName);
        Assert.IsNull(config.DataServer);
        Assert.IsFalse(config.Features.Trickplay);
        Assert.AreEqual(TagService.MaxFilesPerChange, config.MaxFilesPerTagChange);
        Assert.AreEqual(10, config.SeekSeconds);
        Assert.AreEqual(new ExternalPlayer("VLC", "vlc://{url}"), config.ExternalPlayer);
        Assert.IsTrue(config.TrickplayHover);
        Assert.IsTrue(config.SearchExplain);
        // Directory.Build.props with its pre-release part (2.0.0-rc.1), without the commit the SDK appends to the
        // informational version.
        var built = typeof(ClientConfig)
            .Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>()
            .Single()
            .InformationalVersion;
        Assert.AreEqual(built.Split('+')[0], config.Version);
        StringAssert.StartsWith(config.Version, typeof(ClientConfig).Assembly.GetName().Version!.ToString(3));
    }

    [TestMethod]
    public async Task SearchExplanationCanBeTurnedOff()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsTrue(settings.Values.Search.Explain);

        settings.Values.Search.Explain = false;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.IsFalse((await GetAsync<ClientConfig>($"{V1}/config")).SearchExplain);
        Assert.IsFalse((await GetAsync<SettingsView>($"{V1}/settings")).Values.Search.Explain);
    }

    [TestMethod]
    public async Task VideoLoopCanBeTurnedOnByDefault()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsFalse(settings.Values.Player.Loop);
        Assert.IsFalse((await GetAsync<ClientConfig>($"{V1}/config")).Loop);

        settings.Values.Player.Loop = true;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.IsTrue((await GetAsync<ClientConfig>($"{V1}/config")).Loop);
        Assert.IsTrue((await GetAsync<SettingsView>($"{V1}/settings")).Values.Player.Loop);
    }

    [TestMethod]
    public async Task SearchHistorySizeIsSentToTheClientAndChecked()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.AreEqual(10, settings.Values.Search.HistorySize);
        Assert.AreEqual(10, (await GetAsync<ClientConfig>($"{V1}/config")).SearchHistory);

        settings.Values.Search.HistorySize = 0;
        using var off = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);
        var config = await GetAsync<ClientConfig>($"{V1}/config");
        settings.Values.Search.HistorySize = SettingsService.MaxSearchHistory + 1;
        using var tooMany = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, off.StatusCode);
        Assert.AreEqual(0, config.SearchHistory);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
        StringAssert.Contains(await tooMany.Content.ReadAsStringAsync(Token), "search.historySize");
    }

    [TestMethod]
    public async Task SingleViewOriginalsAreOffByDefaultAndCanBeTurnedOn()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsFalse(settings.Values.Thumbnails.SingleViewOriginals);
        Assert.IsFalse((await GetAsync<ClientConfig>($"{V1}/config")).SingleViewOriginals);

        settings.Values.Thumbnails.SingleViewOriginals = true;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.IsTrue((await GetAsync<ClientConfig>($"{V1}/config")).SingleViewOriginals);
        Assert.IsTrue((await GetAsync<SettingsView>($"{V1}/settings")).Values.Thumbnails.SingleViewOriginals);
    }

    [TestMethod]
    public async Task AnimatedHoverIsOnByDefaultAndCanBeTurnedOff()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsTrue(settings.Values.Thumbnails.AnimatedHover);
        Assert.IsTrue((await GetAsync<ClientConfig>($"{V1}/config")).AnimatedHover);

        settings.Values.Thumbnails.AnimatedHover = false;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.IsFalse((await GetAsync<ClientConfig>($"{V1}/config")).AnimatedHover);
    }

    [TestMethod]
    public async Task ExternalPlayerCanBeChangedOrRemoved()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        settings.Values.Player.ExternalName = "PotPlayer";
        settings.Values.Player.ExternalUrl = "potplayer://";
        using (var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        }

        Assert.AreEqual(
            new ExternalPlayer("PotPlayer", "potplayer://"),
            (await GetAsync<ClientConfig>($"{V1}/config")).ExternalPlayer
        );

        settings.Values.Player.ExternalUrl = "";
        using (var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        }

        Assert.IsNull((await GetAsync<ClientConfig>($"{V1}/config")).ExternalPlayer);
    }

    [TestMethod]
    public async Task RootPathIsOnlySentWhenCopyingPathsIsOn()
    {
        Assert.IsNull((await GetAsync<ClientConfig>($"{V1}/config")).RootPath);
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsFalse(settings.Values.Browse.CopyPaths);

        settings.Values.Browse.CopyPaths = true;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        // The client appends the root-relative paths to it, with the separator it ends with.
        Assert.AreEqual(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(_library.Root)) + Path.DirectorySeparatorChar,
            (await GetAsync<ClientConfig>($"{V1}/config")).RootPath
        );
        Assert.IsTrue((await GetAsync<SettingsView>($"{V1}/settings")).Values.Browse.CopyPaths);
    }

    [TestMethod]
    public async Task DefaultThemeCanBeChanged()
    {
        Assert.AreEqual(Theme.System, (await GetAsync<ClientConfig>($"{V1}/config")).Theme);
        var settings = await GetAsync<SettingsView>($"{V1}/settings");

        settings.Values.Appearance.Theme = Theme.Light;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        // The client compares the names: the API sends them in camelCase.
        using var config = await _client.GetAsync($"{V1}/config", Token);
        StringAssert.Contains(await config.Content.ReadAsStringAsync(Token), "\"theme\":\"light\"");
    }

    [TestMethod]
    public async Task ResolutionsAreShownAndReadUnlessTurnedOff()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsTrue(settings.Values.Browse.ShowResolution);
        Assert.IsTrue(settings.Values.Scan.ReadResolution);
        Assert.IsTrue((await GetAsync<ClientConfig>($"{V1}/config")).ShowResolution);

        settings.Values.Browse.ShowResolution = false;
        settings.Values.Scan.ReadResolution = false;
        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.IsFalse((await GetAsync<ClientConfig>($"{V1}/config")).ShowResolution);
        Assert.IsFalse((await GetAsync<SettingsView>($"{V1}/settings")).Values.Scan.ReadResolution);
    }

    [TestMethod]
    public async Task ResolutionMarksSendTheirThresholdsOnlyWhenOn()
    {
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        Assert.IsFalse(settings.Values.Browse.ResolutionMark);
        Assert.AreEqual(
            (1500, 720),
            (settings.Values.Browse.ImageHighResolutionPixels, settings.Values.Browse.VideoHighResolutionPixels)
        );
        Assert.IsNull((await GetAsync<ClientConfig>($"{V1}/config")).ResolutionMark);

        settings.Values.Browse.ResolutionMark = true;
        settings.Values.Browse.VideoHighResolutionPixels = 0;
        using (var refused = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        settings.Values.Browse.ImageHighResolutionPixels = 2000;
        settings.Values.Browse.VideoHighResolutionPixels = 1080;
        using (var saved = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        }

        Assert.AreEqual(
            new ResolutionThresholds(2000, 1080),
            (await GetAsync<ClientConfig>($"{V1}/config")).ResolutionMark
        );

        settings.Values.Browse.ResolutionMark = false;
        using (var off = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, off.StatusCode);
        }

        Assert.IsNull((await GetAsync<ClientConfig>($"{V1}/config")).ResolutionMark);
        Assert.AreEqual(1080, (await GetAsync<SettingsView>($"{V1}/settings")).Values.Browse.VideoHighResolutionPixels);
    }

    [TestMethod]
    public async Task SettingsChangeTheClientConfigRightAway()
    {
        var view = await GetAsync<SettingsView>($"{V1}/settings");
        var configured = view.Values.Browse.DefaultPageSize;
        view.Values.Browse.DefaultPageSize = 25;
        view.Values.Search.DefaultPageSize = 40;
        view.Values.Thumbnails.LargeImageKilobytes = 2048;

        using var saved = await _client.PutAsJsonAsync($"{V1}/settings", view.Values, Json, Token);
        var config = await GetAsync<ClientConfig>($"{V1}/config");
        view.Values.Browse.MaxPageSize = 0;
        using var invalid = await _client.PutAsJsonAsync($"{V1}/settings", view.Values, Json, Token);
        using var reset = await _client.DeleteAsync($"{V1}/settings", Token);
        var afterReset = await GetAsync<ClientConfig>($"{V1}/config");

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.AreEqual(25, config.PageSize);
        Assert.AreEqual(40, config.SearchPageSize);
        Assert.AreEqual(2048 * 1024L, config.LargeImageSize);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        StringAssert.Contains(await invalid.Content.ReadAsStringAsync(Token), "browse.maxPageSize");
        Assert.AreEqual(HttpStatusCode.OK, reset.StatusCode);
        Assert.AreEqual(configured, afterReset.PageSize);
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
