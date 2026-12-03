using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// Why a change of settings by level is refused (<c>PATCH settings</c>, <c>PATCH me/preferences</c>): each refusal's
/// key and message, the first one kept when a key is refused twice, and nothing saved.
/// </summary>
[TestClass]
public sealed class SettingChangeRefusalTests
{
    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task EachRefusalSaysWhy()
    {
        var admin = await AdminAsync(Factory());

        var unknown = await ErrorsAsync(admin, "tenant", new() { ["player.nothing"] = 1, ["player.seekSeconds"] = 0 });
        var wrongType = await ErrorsAsync(admin, "tenant", new() { ["player.seekSeconds"] = "soon" });
        var notLockable = await ErrorsAsync(admin, "tenant", new(), lockKeys: ["scan.parallelism"]);
        var both = await ErrorsAsync(
            admin,
            "tenant",
            new() { ["player.seekSeconds"] = 0 },
            lockKeys: ["player.seekSeconds"],
            unlockKeys: ["player.seekSeconds"]
        );
        var serverOnly = await ErrorsAsync(admin, "tenant", new() { ["scan.parallelism"] = 9 });
        var perSpace = await ErrorsAsync(admin, "server", new() { ["scan.excludedFolders"] = new JsonArray("Old") });
        var preference = await ErrorsAsync(admin, null, new(), lockKeys: ["player.loop"], preferences: true);

        Assert.AreEqual(
            "player.nothing: There is no such setting.\n" + "player.seekSeconds: The jump must be between 1 and 600.",
            unknown
        );
        Assert.AreEqual("player.seekSeconds: This value has the wrong type for this setting.", wrongType);
        Assert.AreEqual("scan.parallelism: This setting cannot be locked here.", notLockable);
        Assert.AreEqual(
            "player.seekSeconds: A setting cannot be locked and unlocked at once.",
            both,
            "the first refusal of a key is kept"
        );
        Assert.AreEqual(
            "scan.parallelism: A setting of the whole server: only server administrators change it.",
            serverOnly
        );
        Assert.AreEqual("scan.excludedFolders: Set for each space, in its own settings.", perSpace);
        Assert.AreEqual("player.loop: This setting cannot be locked here.", preference);
    }

    [TestMethod]
    public async Task LockedValuesSayWhoLockedThem()
    {
        var admin = await AdminAsync(Factory(settings => settings["Sfe:Locked:0"] = "player.loop"));
        using var locked = await PatchAsync(
            admin,
            "server",
            new() { ["player.seekSeconds"] = 15 },
            lockKeys: ["player.seekSeconds"],
            unlockKeys: null
        );
        Assert.AreEqual(HttpStatusCode.OK, locked.StatusCode);

        var byServer = await ErrorsAsync(admin, "tenant", new() { ["player.seekSeconds"] = 20 });
        var byConfiguration = await ErrorsAsync(admin, "server", new() { ["player.loop"] = true });

        Assert.AreEqual("player.seekSeconds: Locked by the server's settings: it cannot be changed here.", byServer);
        Assert.AreEqual("player.loop: Set by the server's configuration: it cannot be changed here.", byConfiguration);
    }

    /// <summary>The refusal's errors as <c>key: message</c> lines, after checking it was refused.</summary>
    private async Task<string> ErrorsAsync(
        HttpClient client,
        string? level,
        Dictionary<string, JsonNode?> values,
        string[]? lockKeys = null,
        string[]? unlockKeys = null,
        bool preferences = false
    )
    {
        using var response = preferences
            ? await client.PatchAsJsonAsync(
                $"{V1}/me/preferences",
                new SettingChanges(values, lockKeys),
                TestContext.CancellationToken
            )
            : await PatchAsync(client, level!, values, lockKeys, unlockKeys);
        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, body);
        var errors = JsonNode.Parse(body)!["errors"]!.AsObject();
        return string.Join(
            "\n",
            errors.Select(error => $"{error.Key}: {string.Join(" | ", error.Value!.AsArray().Select(m => (string?)m))}")
        );
    }

    private Task<HttpResponseMessage> PatchAsync(
        HttpClient client,
        string level,
        Dictionary<string, JsonNode?> values,
        string[]? lockKeys,
        string[]? unlockKeys
    ) =>
        client.PatchAsJsonAsync(
            $"{V1}/settings?level={level}",
            new SettingChanges(values, lockKeys, unlockKeys),
            TestContext.CancellationToken
        );

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }

    private async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var client = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        _disposables.Add(client);
        return client;
    }
}
