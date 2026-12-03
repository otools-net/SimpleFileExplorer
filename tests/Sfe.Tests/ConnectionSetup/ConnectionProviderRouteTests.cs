using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.ConnectionSetup;

/// <summary>
/// How a kind of connection is set up (<c>api/connections/providers</c>, <c>…/{kind}</c>): the list of every kind,
/// the settings of a provider's app (Dropbox's app key, a server setting, read from the configuration and the
/// settings of before as they were), its secret written only (a private file, never in an answer or
/// <c>settings.json</c>), the return address to register, the test.
/// </summary>
[TestClass]
public sealed class ConnectionProviderRouteTests
{
    private const string Providers = $"{V1}/connections/providers";
    private const string Dropbox = $"{Providers}/dropbox";

    private TestLibrary _library = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null) =>
        ApiClients
            .CreateFactory(_library, configure)
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services => services.AddSingleton<IConnectionProvider>(new FakeProvider()))
            );

    [TestMethod]
    public async Task DropboxIsOfferedOnceItHasAnAppKey()
    {
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var before = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);
        Assert.IsFalse(before!.Offered);
        Assert.AreEqual(ProviderSetupView.NoSecret, before.AppSecret);
        // The return address registered at the provider: unversioned for good.
        StringAssert.EndsWith(before.ReturnAddress, ApiRoutes.OAuthCallback);
        Assert.IsNull(
            (await admin.GetFromJsonAsync<ProviderSetupView>($"{V1}/connections/providers/fake", Cancel))!.AppSecret
        );
        Assert.AreEqual(
            HttpStatusCode.NotFound,
            (await admin.GetAsync($"{V1}/connections/providers/nope", Cancel)).StatusCode
        );

        using var wrong = await PatchAsync(admin, new() { ["connections.dropbox.appKey"] = "not a key!" });
        using var saved = await PatchAsync(admin, new() { ["connections.dropbox.appKey"] = " abc123 " });

        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Cancel), "connections.dropbox.appKey");
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        Assert.IsTrue((await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel))!.Offered);
        using var config = JsonDocument.Parse(await admin.GetStringAsync($"{V1}/config", Cancel));
        CollectionAssert.Contains(
            config
                .RootElement.GetProperty("connections")
                .GetProperty("kinds")
                .EnumerateArray()
                .Select(k => k.GetProperty("kind").GetString())
                .ToArray(),
            "dropbox"
        );
        Assert.AreEqual(SettingLevel.Server, SettingCatalog.Find("connections.dropbox.appKey")!.Scope);
    }

    [TestMethod]
    public async Task TheListNamesEveryKindWithTheSettingsOfItsApp()
    {
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var before = (await admin.GetFromJsonAsync<List<ProviderSetupView>>(Providers, Cancel))!;
        using var saved = await PatchAsync(admin, new() { ["connections.dropbox.appKey"] = "abc123" });
        var after = (await admin.GetFromJsonAsync<List<ProviderSetupView>>(Providers, Cancel))!;

        var dropbox = before.Single(p => p.Kind == "dropbox");
        Assert.IsTrue(dropbox.Allowed);
        Assert.IsFalse(dropbox.Offered);
        Assert.AreEqual("globe", dropbox.Icon);
        var key = dropbox.Fields.Single();
        Assert.AreEqual(("connections.dropbox.appKey", "appKey", null), (key.Key, key.Id, key.Value));
        Assert.IsNotNull(SettingCatalog.Find(key.Key), "The field is a setting");
        var fake = before.Single(p => p.Kind == "fake");
        Assert.IsEmpty(fake.Fields);
        Assert.IsNull(fake.AppSecret);
        Assert.IsTrue(fake.Offered);
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
        Assert.AreEqual("abc123", after.Single(p => p.Kind == "dropbox").Fields.Single().Value);
        Assert.IsTrue(after.Single(p => p.Kind == "dropbox").Offered);
    }

    [TestMethod]
    public async Task GoogleDriveIsOfferedOnceItHasAClientIdAndItsSecret()
    {
        const string GoogleDrive = $"{Providers}/google-drive";
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var saved = await PatchAsync(
            admin,
            new() { ["connections.google-drive.clientId"] = "123-abc.apps.googleusercontent.com" }
        );
        var idOnly = await admin.GetFromJsonAsync<ProviderSetupView>(GoogleDrive, Cancel);
        using var secret = await admin.PutAsJsonAsync($"{GoogleDrive}/secret", new AppSecretInput("s3cret"), Cancel);
        var both = await admin.GetFromJsonAsync<ProviderSetupView>(GoogleDrive, Cancel);

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        Assert.AreEqual(("Google Drive", true, false), (idOnly!.Name, idOnly.AppSecretRequired, idOnly.Offered));
        Assert.AreEqual(HttpStatusCode.NoContent, secret.StatusCode);
        Assert.IsTrue(both!.Offered);
        Assert.AreEqual("123-abc.apps.googleusercontent.com", both.Fields.Single().Value);
        Assert.IsFalse((await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel))!.AppSecretRequired);
        Assert.AreEqual(SettingLevel.Server, SettingCatalog.Find("connections.google-drive.clientId")!.Scope);
    }

    [TestMethod]
    public async Task GoogleDrivesClientIsReadFromTheConfiguration()
    {
        await using var factory = Factory(settings =>
        {
            settings["Sfe:Connections:google-drive:ClientId"] = "123-abc.apps.googleusercontent.com";
            settings["Sfe:Connections:google-drive:ClientSecret"] = "s3cret";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var setup = await admin.GetFromJsonAsync<ProviderSetupView>($"{Providers}/google-drive", Cancel);

        Assert.IsTrue(setup!.Offered);
        Assert.AreEqual(ProviderSetupView.SecretInConfiguration, setup.AppSecret);
    }

    [TestMethod]
    public async Task AKindNotAllowedIsListedButNotOffered()
    {
        await using var factory = Factory(settings =>
        {
            settings["Sfe:Connections:Providers:0"] = "fake";
            settings["Sfe:Connections:Dropbox:AppKey"] = "abc123";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var dropbox = (await admin.GetFromJsonAsync<List<ProviderSetupView>>(Providers, Cancel))!.Single(p =>
            p.Kind == "dropbox"
        );

        Assert.IsFalse(dropbox.Allowed);
        Assert.IsFalse(dropbox.Offered);
        Assert.AreEqual("abc123", dropbox.Fields.Single().Value);
    }

    [TestMethod]
    public async Task AnAppKeyInTheConfigurationIsReadAsBefore()
    {
        await using var factory = Factory(settings => settings["Sfe:Connections:Dropbox:AppKey"] = " fromconfig ");
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var setup = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);
        using var settings = JsonDocument.Parse(await admin.GetStringAsync($"{V1}/settings?level=server", Cancel));

        Assert.IsTrue(setup!.Offered);
        Assert.AreEqual("fromconfig", setup.Fields.Single().Value);
        Assert.AreEqual(
            "fromconfig",
            settings
                .RootElement.GetProperty("values")
                .GetProperty("connections")
                .GetProperty("dropbox")
                .GetProperty("appKey")
                .GetString()
        );
    }

    [TestMethod]
    public async Task AnAppKeySavedByAnEarlierVersionStillApplies()
    {
        // settings.json as 1.x wrote it: the app key under connections.dropbox.
        Directory.CreateDirectory(Path.GetDirectoryName(_library.SettingsPath)!);
        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "connections": { "enabled": true, "dropbox": { "appKey": "kept1" } } }""",
            Cancel
        );
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var setup = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);

        Assert.IsTrue(setup!.Offered);
        Assert.AreEqual("kept1", setup.Fields.Single().Value);
    }

    [TestMethod]
    public async Task EveryProviderAppIsListed()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        await ApiClients.SetUpAsync(factory, Cancel);

        var providers = factory.Services.GetRequiredService<ConnectionProviders>().All;

        CollectionAssert.AreEquivalent(
            providers.Select(p => p.App).OfType<ProviderApp>().ToArray(),
            ProviderApps.All.ToArray(),
            "A provider's app is listed in ProviderApps (its settings are static)"
        );
        foreach (var provider in providers.Where(p => p.App is not null))
            Assert.AreEqual(provider.Kind, provider.App!.Kind);
    }

    [TestMethod]
    public async Task TheSecretIsWrittenButNeverReadBack()
    {
        const string Secret = "very-secret-value";
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var empty = await admin.PutAsJsonAsync($"{Dropbox}/secret", new AppSecretInput(" "), Cancel);
        using var fake = await admin.PutAsJsonAsync(
            $"{V1}/connections/providers/fake/secret",
            new AppSecretInput("x"),
            Cancel
        );
        using var set = await admin.PutAsJsonAsync($"{Dropbox}/secret", new AppSecretInput(Secret), Cancel);

        Assert.AreEqual(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, fake.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, set.StatusCode);
        var status = await admin.GetStringAsync(Dropbox, Cancel);
        StringAssert.Contains(status, $"\"{ProviderSetupView.SecretOnPage}\"");
        foreach (var answer in new[] { status, await admin.GetStringAsync($"{V1}/settings?level=server", Cancel) })
            Assert.DoesNotContain(Secret, answer);
        Assert.IsFalse(File.Exists(_library.SettingsPath) && File.ReadAllText(_library.SettingsPath).Contains(Secret));
        var secrets = factory.Services.GetRequiredService<ProviderSecrets>();
        Assert.AreEqual(Secret, secrets.Get("dropbox"));
        Assert.IsTrue(secrets.Directory.StartsWith(_library.BasePath, StringComparison.OrdinalIgnoreCase));

        using var removed = await admin.DeleteAsync($"{Dropbox}/secret", Cancel);
        Assert.AreEqual(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.AreEqual(
            ProviderSetupView.NoSecret,
            (await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel))!.AppSecret
        );
    }

    [TestMethod]
    public async Task ASecretInTheConfigurationWins()
    {
        await using var factory = Factory(settings => settings["Sfe:Connections:Dropbox:AppSecret"] = "from-config");
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var status = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);

        Assert.AreEqual(ProviderSetupView.SecretInConfiguration, status!.AppSecret);
    }

    [TestMethod]
    public async Task TheTestAnswersWhatTheProviderFound()
    {
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var fake = await admin.PostAsync($"{V1}/connections/providers/fake/test", null, Cancel);
        using var dropbox = await admin.PostAsync($"{Dropbox}/test", null, Cancel);

        Assert.IsTrue((await fake.Content.ReadFromJsonAsync<ProviderTest>(Cancel))!.Ok);
        // No app key: nothing is sent to Dropbox, and the test says why.
        Assert.IsFalse((await dropbox.Content.ReadFromJsonAsync<ProviderTest>(Cancel))!.Ok);
    }

    [TestMethod]
    public async Task OnlyWhoMayChangeTheServerSettingsSeesThem()
    {
        await using var factory = Factory();
        await ApiClients.SetUpAsync(factory, Cancel);
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Cancel)).Single().Id;
        var admins = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Administrators, Cancel))!;
        await accounts.CreateUserAsync(new("alice", Password: "alice-password", GroupIds: [admins.Id]), null, Cancel);
        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", Cancel);

        // A library's administrator, not the server's.
        Assert.AreEqual(HttpStatusCode.Forbidden, (await alice.GetAsync(Dropbox, Cancel)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await alice.GetAsync(Providers, Cancel)).StatusCode);
        using var put = await alice.PutAsJsonAsync($"{Dropbox}/secret", new AppSecretInput("x"), Cancel);
        Assert.AreEqual(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await alice.PostAsync($"{Dropbox}/test", null, Cancel)).StatusCode);
    }

    [TestMethod]
    public async Task AConnectionRequestSetsUpTheKindOnTheWay()
    {
        await using var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var checkedOnly = await AuthorizeAsync(admin, "abc123", validateOnly: true);
        var afterCheck = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);
        using var wrong = await AuthorizeAsync(admin, "not a key", validateOnly: true);
        using var unknown = await admin.PostAsJsonAsync(
            $"{V1}/connections/authorize",
            Request("abc123", kind: "fake"),
            Cancel
        );
        using var begun = await AuthorizeAsync(admin, "abc123");
        var afterBegin = await admin.GetFromJsonAsync<ProviderSetupView>(Dropbox, Cancel);

        Assert.AreEqual(
            HttpStatusCode.NoContent,
            checkedOnly.StatusCode,
            await checkedOnly.Content.ReadAsStringAsync(Cancel)
        );
        Assert.IsFalse(afterCheck!.Offered, "A check saves nothing");
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Cancel), "app.appKey");
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown.StatusCode, "The fake kind has no app");
        Assert.AreEqual(HttpStatusCode.OK, begun.StatusCode, await begun.Content.ReadAsStringAsync(Cancel));
        StringAssert.Contains(await begun.Content.ReadAsStringAsync(Cancel), "client_id=abc123");
        Assert.IsTrue(afterBegin!.Offered);
        Assert.AreEqual("abc123", afterBegin.Fields.Single().Value);
    }

    [TestMethod]
    public async Task OnlyTheServersAdministratorsSetUpAKindOnTheWay()
    {
        await using var factory = Factory();
        await ApiClients.SetUpAsync(factory, Cancel);
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Cancel)).Single().Id;
        var admins = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Administrators, Cancel))!;
        await accounts.CreateUserAsync(new("alice", Password: "alice-password", GroupIds: [admins.Id]), null, Cancel);
        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", Cancel);

        using var refused = await AuthorizeAsync(alice, "abc123", validateOnly: true);

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    private Task<HttpResponseMessage> AuthorizeAsync(HttpClient client, string key, bool validateOnly = false) =>
        client.PostAsJsonAsync(
            $"{V1}/connections/authorize{(validateOnly ? "?validateOnly=true" : "")}",
            Request(key),
            Cancel
        );

    private static object Request(string key, string kind = "dropbox") =>
        new
        {
            kind,
            level = "account",
            name = "Mine",
            method = "oAuthRedirect",
            app = new Dictionary<string, string> { ["appKey"] = key },
        };

    [TestMethod]
    public void TheSettingsKeepOnlyTheDeclaredFieldsOfTheApps()
    {
        var json = JsonNode.Parse(
            """{ "enabled": true, "dropbox": { "appKey": " abc ", "other": "x" }, "nope": { "appKey": "y" } }"""
        )!;
        var settings = json.Deserialize<ConnectionSettings>(SettingsStore.Json)!;

        settings.Normalize();
        var keys = SettingKeys.Flatten(SettingKeys.ToJson(new EditableSettings { Connections = settings })).Keys;
        var options = new Otools.Net.Sfe.Core.Options.Server.ConnectionOptions();
        settings.ApplyTo(options);

        Assert.AreEqual("abc", settings.AppValue("dropbox", "appKey"));
        CollectionAssert.Contains(keys.ToArray(), "connections.dropbox.appKey");
        Assert.IsFalse(keys.Any(k => k.Contains("other") || k.Contains("nope")), string.Join(", ", keys));
        Assert.AreEqual("abc", options.AppValue("Dropbox", "AppKey"), "Kinds and ids ignore case");
        settings.Apps = new ConnectionSettings().Apps;
        settings.ApplyTo(options);
        Assert.IsNull(options.AppValue("dropbox", "appKey"), "An empty setting takes the value away");
    }

    private Task<HttpResponseMessage> PatchAsync(HttpClient client, Dictionary<string, JsonNode?> values) =>
        client.PatchAsJsonAsync($"{V1}/settings?level=server", new SettingChanges(values, null, null), Cancel);
}
