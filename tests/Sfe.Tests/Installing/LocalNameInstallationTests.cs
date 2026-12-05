using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Installing;

/// <summary>
/// The name on the local network on the installation page (<c>Sfe:LocalName:*</c>): off by default, the name checked,
/// saved in the installation file, in effect after a restart.
/// </summary>
[TestClass]
public sealed class LocalNameInstallationTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private string InstallationFile => Path.Combine(_library.BasePath, "installation.json");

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
    public async Task TheNameIsOffByDefault()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);

        var view = (await GrantAsync(admin)).Settings.LocalName!;

        Assert.IsNull(view.Enabled.Value);
        Assert.IsNull(view.Name.Value, "No name set: sfe");
        Assert.AreEqual(LocalNameState.Off, view.State);
    }

    [TestMethod]
    public async Task TheNameIsSavedInLowerCaseWithoutLocalAndAppliesAfterARestart()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);
        await GrantAsync(admin);

        using var response = await SaveAsync(
            admin,
            new InstallationInput(AnnounceName: true, LocalName: " Photos.local ")
        );
        var saved = (await response.Content.ReadFromJsonAsync<InstallationSaved>(Json, TestContext.CancellationToken))!;
        var file = JsonNode.Parse(await File.ReadAllTextAsync(InstallationFile, TestContext.CancellationToken))!;

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("True", file["Sfe"]!["LocalName"]!["Enabled"]!.GetValue<string>());
        Assert.AreEqual("photos", file["Sfe"]!["LocalName"]!["Name"]!.GetValue<string>());
        Assert.IsTrue(saved.RestartRequired, "The announcer decides at start");
        Assert.AreEqual(LocalNameState.Off, saved.Settings.LocalName!.State);
    }

    [TestMethod]
    [DataRow("my photos")]
    [DataRow("-sfe")]
    [DataRow("sfe.home")]
    public async Task ANameThatIsNotOneDnsLabelIsRefused(string name)
    {
        var admin = await ApiClients.SetUpAsync(Factory(), TestContext.CancellationToken);
        await GrantAsync(admin);

        using var response = await SaveAsync(admin, new InstallationInput(LocalName: name));
        var problem = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.IsNotNull(problem!["errors"]!["localName"]);
        Assert.IsFalse(File.Exists(InstallationFile) && File.ReadAllText(InstallationFile).Contains("LocalName"));
    }

    [TestMethod]
    public async Task ANameAnnouncedIsOfferedForThePhoneAndToldByTheExposureCheck()
    {
        // The test servers listen at appsettings.json's http://*:5080, on the fake network's one card.
        var factory = Factory(settings => settings[LocalNameSettings.EnabledKey] = "true");
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var status = await SettledAsync(factory);
        var transport = ((FakeMdnsNetwork)factory.Services.GetRequiredService<MdnsNetwork>()).Transport!;
        var phone = new IPEndPoint(IPAddress.Parse("192.168.1.30"), MdnsResponder.Port);
        var question = new DnsMessage(0, false, [new DnsQuestion("sfe.local", DnsTypes.A)], [], [], []);

        var token = TestContext.CancellationToken;
        var addresses = await admin.GetFromJsonAsync<NetworkAddresses>($"{V1}/system/addresses", token);
        var exposure = await admin.GetFromJsonAsync<JsonObject>($"{V1}/system/exposure", token);
        var before = transport.Sent.Count;
        transport.Receive(new MdnsPacket(DnsWriter.Write(question), phone, FakeMdnsNetwork.Card.Index));
        await transport.WaitForSentAsync(before + 1, TestContext.CancellationToken);
        var answer = DnsReader.Read(transport.Sent.Last().Packet)!;

        Assert.AreEqual(LocalNameState.Announced, status.State);
        Assert.AreEqual("http://sfe.local:5080", addresses!.Addresses[^1], "Last: some phones don't resolve .local");
        Assert.Contains("\"local-name\"", exposure!.ToJsonString());
        Assert.AreEqual("C0A80114", Convert.ToHexString(answer.Answers.Single().Data));
    }

    [TestMethod]
    public async Task AServerListeningOnThisComputerOnlyDoesNotAnnounceItsName()
    {
        var factory = Factory(settings =>
        {
            settings[LocalNameSettings.EnabledKey] = "true";
            settings[InstallationSettings.UrlsKey] = "http://localhost:5080";
        });

        var status = await SettledAsync(factory);

        Assert.AreEqual(LocalNameState.NoLocalNetwork, status.State);
        Assert.IsNull(status.Origin);
    }

    [TestMethod]
    public async Task ALocalServerDoesNotAnnounceItsName()
    {
        var factory = Factory(settings =>
        {
            settings[LocalNameSettings.EnabledKey] = "true";
            settings.Remove(ServerModes.Key);
        });

        var status = await SettledAsync(factory);

        Assert.AreEqual(LocalNameState.LocalMode, status.State);
    }

    /// <summary>
    /// The announcer's status once it decided (after the server started) and, when it announces, finished probing.
    /// </summary>
    private async Task<LocalNameStatus> SettledAsync(WebApplicationFactory<Program> factory)
    {
        var status = factory.Services.GetRequiredService<LocalNameStatus>();
        var waited = Stopwatch.StartNew();
        while (status.State is LocalNameState.Off or LocalNameState.Starting && waited.Elapsed.TotalSeconds < 10)
            await Task.Delay(20, TestContext.CancellationToken);
        return status;
    }

    private async Task<HttpResponseMessage> SaveAsync(HttpClient client, InstallationInput input) =>
        await client.PutAsJsonAsync($"{V1}/installation", input, TestContext.CancellationToken);

    private async Task<InstallationGrant> GrantAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            $"{V1}/installation/check",
            new InstallationCheck(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var grant = (await response.Content.ReadFromJsonAsync<InstallationGrant>(Json, TestContext.CancellationToken))!;
        client.DefaultRequestHeaders.Remove(InstallationAccess.Header);
        client.DefaultRequestHeaders.Add(InstallationAccess.Header, grant.Token);
        return grant;
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }
}
