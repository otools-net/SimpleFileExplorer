using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// <c>browse.dashboard</c>: the dashboard's cards by column, empty for the client's own layout; a library's default
/// that each account may replace with its own, answered by <c>GET api/config</c> as <c>dashboard</c>.
/// </summary>
[TestClass]
public sealed class DashboardLayoutTests
{
    private const string Key = "browse.dashboard";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _admin.Dispose();
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public void ItIsAUserSetting() => Assert.AreEqual(SettingLevel.User, SettingCatalog.Find(Key)!.Scope);

    [TestMethod]
    public async Task TheLibrarysDefaultAppliesUntilTheAccountSavesItsOwn()
    {
        var byDefault = await LayoutAsync();
        await PatchAsync($"{V1}/settings?level=tenant", "files,scan|tasks", HttpStatusCode.OK);
        var library = await LayoutAsync();
        await PatchAsync($"{V1}/me/preferences", "recent|files", HttpStatusCode.OK);
        var own = await LayoutAsync();
        await PatchAsync($"{V1}/me/preferences", "files,scan|tasks", HttpStatusCode.OK);
        var back = await LayoutAsync();
        await PatchAsync($"{V1}/settings?level=tenant", "places|storage", HttpStatusCode.OK);

        Assert.AreEqual("", byDefault, "Empty: the client's own layout");
        Assert.AreEqual("files,scan|tasks", library);
        Assert.AreEqual("recent|files", own, "The account's own layout wins over the library's");
        Assert.AreEqual("files,scan|tasks", back);
        Assert.AreEqual("places|storage", await LayoutAsync(), "The library's value again follows it");
    }

    [TestMethod]
    public async Task SpacesAreDroppedAndOtherCharactersRefused()
    {
        await PatchAsync($"{V1}/me/preferences", " files, places | recent ", HttpStatusCode.OK);
        var spaced = await LayoutAsync();
        await PatchAsync($"{V1}/me/preferences", "files;<script>", HttpStatusCode.BadRequest);
        await PatchAsync($"{V1}/me/preferences", new string('a', 1001), HttpStatusCode.BadRequest);

        Assert.AreEqual("files,places|recent", spaced);
        Assert.AreEqual("files,places|recent", await LayoutAsync(), "A refused layout changes nothing");
    }

    private async Task<string?> LayoutAsync()
    {
        var config = await _admin.GetFromJsonAsync<JsonObject>($"{V1}/config", Json, Token);
        return config!["dashboard"]?.GetValue<string>();
    }

    private async Task PatchAsync(string url, string value, HttpStatusCode expected)
    {
        using var response = await _admin.PatchAsJsonAsync(
            url,
            new SettingChanges(new Dictionary<string, JsonNode?> { [Key] = value }, null, null),
            Json,
            Token
        );
        Assert.AreEqual(expected, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }
}
