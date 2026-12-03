using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.WebSecurity;

/// <summary>
/// The version and the hosting are not told to strangers (audit B5): <c>GET migration</c> and <c>GET setup</c> give
/// them while their pages need them (an update due, the setup open), with the setup code, or after sign-in.
/// </summary>
[TestClass]
public sealed class VersionDisclosureTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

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
    public async Task AStrangerAfterTheSetupLearnsNeitherVersionNorHosting()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        using var admin = await ApiClients.SetUpAsync(factory, Token);
        using var stranger = ApiClients.Create(factory);

        var migration = await GetAsync<MigrationInfo>(stranger, "migration");
        var setup = await GetAsync<SetupInfo>(stranger, "setup");

        Assert.AreEqual(MigrationStatus.None, migration.Status);
        Assert.AreEqual("", migration.AppVersion);
        Assert.IsNull(migration.DatabaseVersion);
        Assert.AreEqual(HostingKind.Other, migration.Hosting);
        Assert.IsFalse(setup.Available);
        Assert.AreEqual(HostingKind.Other, setup.Hosting);
    }

    [TestMethod]
    public async Task ASignedInCallerOrTheSetupCodeIsTold()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        using var admin = await ApiClients.SetUpAsync(factory, Token);
        using var withCode = ApiClients.Create(factory);
        withCode.DefaultRequestHeaders.Add(MigrationEndpoints.SetupCodeHeader, TestLibrary.SetupCode);
        var version = MigrationCoordinator.AppVersion.ToString();

        var signedIn = await GetAsync<MigrationInfo>(admin, "migration");
        var coded = await GetAsync<MigrationInfo>(withCode, "migration");
        var setup = await GetAsync<SetupInfo>(admin, "setup");

        Assert.AreEqual(version, signedIn.AppVersion);
        Assert.AreEqual(version, signedIn.DatabaseVersion);
        Assert.AreEqual(version, coded.AppVersion);
        Assert.AreEqual(SetupEndpoints.DetectHosting(), setup.Hosting);
    }

    [TestMethod]
    public async Task TheSetupPageIsToldWhileTheSetupIsOpen()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        using var stranger = ApiClients.Create(factory);

        var setup = await GetAsync<SetupInfo>(stranger, "setup");

        Assert.IsTrue(setup.Available);
        Assert.AreEqual(SetupEndpoints.DetectHosting(), setup.Hosting);
    }

    private async Task<T> GetAsync<T>(HttpClient client, string route) =>
        (await client.GetFromJsonAsync<T>($"{V1}/{route}", Json, Token))!;
}
