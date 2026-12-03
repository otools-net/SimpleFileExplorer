using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// <c>Sfe:Security:RequireSecondStep</c> (plan 5.3d, <see cref="SecondStepGuard"/>): an account it concerns without a
/// second step reaches only what turns it on; others, and access tokens, aren't concerned; the exposure check tells of
/// administrators without one.
/// </summary>
[TestClass]
public sealed class SecondStepRequiredTests
{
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
    public async Task AnAdministratorWithoutOneReachesOnlyItsSetupUntilItIsOn()
    {
        var factory = Factory("Administrators");
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        await SamAsync(factory);
        var sam = Keep(await ApiClients.SignInAsync(factory, "sam", "sam-password", Token));

        using var refused = await admin.GetAsync($"{V1}/browse", Token);
        var config = await StatusAsync(admin, "config");
        var status = await StatusAsync(admin, "me/second-step");
        var samsBrowse = await StatusAsync(sam, "browse");
        var setup = await admin.PostAsync($"{V1}/me/second-step", null, Token);
        var secret = Base32.Decode(
            (await setup.Content.ReadFromJsonAsync<JsonObject>(Token))!["secret"]!.GetValue<string>()
        )!;
        using (
            await admin.PostAsJsonAsync(
                $"{V1}/me/second-step/confirm",
                new { code = Totp.Code(secret, Totp.StepOf(DateTimeOffset.UtcNow)) },
                Token
            )
        ) { }
        var afterwards = await StatusAsync(admin, "browse");

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Token), ProblemTypes.SecondStepRequired);
        Assert.AreEqual(HttpStatusCode.OK, config);
        Assert.AreEqual(HttpStatusCode.OK, status);
        Assert.AreEqual(HttpStatusCode.OK, samsBrowse, "Not an administrator");
        Assert.AreEqual(HttpStatusCode.OK, afterwards);
    }

    [TestMethod]
    public async Task EveryoneMeansEveryLocalAccountButTokensStayOutOfIt()
    {
        var factory = Factory("Everyone");
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var samInfo = await SamAsync(factory);
        var sam = Keep(await ApiClients.SignInAsync(factory, "sam", "sam-password", Token));
        var token = await CreateAsync(factory, samInfo.Id, new("Script"), Token);

        Assert.AreEqual(HttpStatusCode.Forbidden, await StatusAsync(sam, "browse"));
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(Keep(Bearer(factory, token.Secret)), "browse"));
    }

    [TestMethod]
    public async Task TheExposureCheckTellsOfAdministratorsWithoutOne()
    {
        var factory = Factory(null);
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));

        var report = await admin.GetFromJsonAsync<JsonObject>($"{V1}/system/exposure", Token);
        var item = report!["items"]!
            .AsArray()
            .Single(i => i!["id"]!.GetValue<string>() == ExposureCheck.AdministratorsWithoutSecondStep);

        Assert.AreEqual("1", item!["detail"]!.GetValue<string>());
    }

    private WebApplicationFactory<Program> Factory(string? requirement)
    {
        var factory = ApiClients.CreateFactory(_library, settings =>
        {
            if (requirement is not null)
                settings["Sfe:Security:RequireSecondStep"] = requirement;
        });
        _disposables.Add(factory);
        return factory;
    }

    /// <summary>Sam, of the Users group, made past the routes (the guard refuses its administrator's).</summary>
    private async Task<UserInfo> SamAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var users = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Users, Token))!.Id;
        var made = await accounts.CreateUserAsync(
            new UserInput("sam", Password: "sam-password", GroupIds: [users]),
            null,
            Token
        );
        return made.Value!;
    }

    private HttpClient Keep(HttpClient client)
    {
        _disposables.Add(client);
        return client;
    }

    private async Task<HttpStatusCode> StatusAsync(HttpClient client, string route)
    {
        using var answer = await client.GetAsync($"{V1}/{route}", Token);
        return answer.StatusCode;
    }
}
