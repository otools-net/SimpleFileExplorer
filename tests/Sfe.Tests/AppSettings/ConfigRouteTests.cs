using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// The parts of <c>GET api/config</c> each session gets by its rights and the settings (copied paths and resolution
/// marks on): an administrator, a user who may only browse, one who may only upload.
/// </summary>
[TestClass]
public sealed class ConfigRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Browse:CopyPaths"] = "true";
            settings["Sfe:Browse:ResolutionMark"] = "true";
            settings["Sfe:Browse:ImageHighResolutionPixels"] = "2000";
            settings["Sfe:Browse:VideoHighResolutionPixels"] = "1080";
        });
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AnAdministratorGetsEveryPartTheirRightsAllow()
    {
        var config = await ConfigAsync(_admin);

        Assert.AreEqual(new ResolutionThresholds(2000, 1080), config.ResolutionMark);
        Assert.AreEqual(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(_library.Root)) + Path.DirectorySeparatorChar,
            config.RootPath
        );
        Assert.AreEqual((ApiClients.AdminName, true), (config.User?.UserName, config.User?.IsServerAdmin));
        Assert.AreEqual(config.Tenant, config.Tenants.Single());
        Assert.IsNotNull(config.Editor);
        Assert.IsNotNull(config.Files);
        Assert.IsNotNull(config.Archives);
        Assert.IsNotNull(config.AccessTokens);
        Assert.IsTrue(config.Flash);
        CollectionAssert.Contains(config.Rights.ToList(), Rights.CopyPaths);
    }

    [TestMethod]
    public async Task AUserWhoMayOnlyBrowseGetsNoneOfTheOptionalParts()
    {
        using var browser = await SignInWithAsync("browser", Rights.Browse);

        var config = await ConfigAsync(browser);

        Assert.AreEqual(new ResolutionThresholds(2000, 1080), config.ResolutionMark, "a setting, not a right");
        Assert.IsNull(config.RootPath, "copying paths is a right");
        Assert.IsNull(config.ExternalPlayer);
        Assert.AreEqual("browser", config.User?.UserName);
        Assert.HasCount(1, config.Tenants);
        Assert.IsNull(config.Editor);
        Assert.IsNull(config.Streaming);
        Assert.IsNull(config.Files);
        Assert.IsNull(config.Archives);
        Assert.IsNull(config.Connections);
        Assert.IsNull(config.AccessTokens);
        Assert.IsFalse(config.Flash, "Flash plays files: it needs files.view");
        CollectionAssert.AreEqual(new[] { Rights.Browse }, config.Rights.ToList());
    }

    [TestMethod]
    public async Task AnyOfTheFileRightsGivesTheFilesPart()
    {
        foreach (var right in new[] { Rights.UploadFiles, Rights.DeleteFiles })
        {
            using var client = await SignInWithAsync($"only-{right.Replace('.', '-')}", Rights.Browse, right);

            var config = await ConfigAsync(client);

            Assert.IsNotNull(config.Files, right);
            Assert.IsNull(config.Archives, right);
        }
    }

    /// <summary>A client signed in as a new user of a group with only <paramref name="rights"/>.</summary>
    private async Task<HttpClient> SignInWithAsync(string name, params string[] rights)
    {
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var group = (
            await accounts.CreateGroupAsync(
                tenant,
                new GroupInput($"{name} group", Rights: rights),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput(name, Password: $"{name}-password-1", GroupIds: [group.Id]),
            null,
            Token
        );
        return await ApiClients.SignInAsync(_factory, name, $"{name}-password-1", Token);
    }

    private async Task<ClientConfig> ConfigAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ClientConfig>($"{V1}/config", Json, Token))!;
}
