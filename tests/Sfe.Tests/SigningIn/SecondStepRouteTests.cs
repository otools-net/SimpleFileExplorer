using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// The second step at sign-in through the routes (audit B3, plan 5.3b): the password alone signs nobody in, the code
/// does; wrong codes wait like wrong passwords; a ticket ends with the password; one's own set up and turned off; an
/// administrator turns another account's off.
/// </summary>
[TestClass]
public sealed class SecondStepRouteTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library, settings => settings["Sfe:Security:MaxFailedSignIns"] = "3");
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _admin.Dispose();
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ThePasswordAloneSignsNobodyInTheCodeDoes()
    {
        var (sam, secret, _) = await SamWithASecondStepAsync();
        var browser = Browser();

        var answer = await SignInAsync(browser);
        var ticket = answer["secondStep"]!.GetValue<string>();
        var before = await ConfigStatusAsync(browser);
        using var done = await CodeAsync(browser, ticket, Totp.Code(secret, Totp.StepOf(DateTimeOffset.UtcNow) + 1));

        Assert.IsNull(answer["user"]?.GetValue<object>(), "Nobody is signed in by the password alone");
        Assert.AreEqual(HttpStatusCode.Unauthorized, before);
        Assert.AreEqual(HttpStatusCode.OK, done.StatusCode, await done.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.OK, await ConfigStatusAsync(browser));
        Assert.AreEqual(
            sam.Id,
            (await done.Content.ReadFromJsonAsync<JsonObject>(Token))!["user"]!["id"]!.GetValue<int>()
        );
    }

    [TestMethod]
    public async Task WrongCodesWaitLikeWrongPasswordsAndARecoveryCodeWorksOnce()
    {
        var (_, _, codes) = await SamWithASecondStepAsync();
        var browser = Browser();
        var ticket = (await SignInAsync(browser))["secondStep"]!.GetValue<string>();

        var answers = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            using var wrong = await CodeAsync(browser, ticket, "000000");
            answers.Add(await wrong.Content.ReadAsStringAsync(Token));
        }
        using var stillWaiting = await CodeAsync(Browser(), ticket, codes[0]);

        StringAssert.Contains(answers[0], "Wrong code");
        StringAssert.Contains(answers[2], "Too many");
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            stillWaiting.StatusCode,
            "Counted for the account from that address"
        );

        var elsewhere = ApiClients.CreateFrom(_factory, "198.51.100.40");
        _disposables.Add(elsewhere);
        var otherTicket = (await SignInAsync(elsewhere))["secondStep"]!.GetValue<string>();
        using var recovered = await CodeAsync(elsewhere, otherTicket, codes[1]);
        var thirdTicket = (await SignInAsync(elsewhere))["secondStep"]!.GetValue<string>();
        using var again = await CodeAsync(elsewhere, thirdTicket, codes[1]);

        Assert.AreEqual(HttpStatusCode.OK, recovered.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, again.StatusCode, "Each recovery code once");
    }

    [TestMethod]
    public async Task ATicketEndsWithThePasswordAndAnAdministratorTurnsItOff()
    {
        var (sam, secret, _) = await SamWithASecondStepAsync();
        var browser = Browser();
        var ticket = (await SignInAsync(browser))["secondStep"]!.GetValue<string>();
        using (
            await _admin.PutAsJsonAsync(
                $"{V1}/access/users/{sam.Id}",
                new UserInput("sam", Password: "sam-new-password", GroupIds: [.. sam.Groups.Select(g => g.GroupId)]),
                Json,
                Token
            )
        ) { }

        using var old = await CodeAsync(browser, ticket, Totp.Code(secret, Totp.StepOf(DateTimeOffset.UtcNow) + 1));
        using var off = await _admin.DeleteAsync($"{V1}/access/users/{sam.Id}/second-step", Token);
        var plain = await SignInAsync(browser, "sam-new-password");

        StringAssert.Contains(await old.Content.ReadAsStringAsync(Token), "expired");
        Assert.AreEqual(HttpStatusCode.NoContent, off.StatusCode);
        Assert.IsNull(plain["secondStep"]?.GetValue<string>());
        Assert.AreEqual(HttpStatusCode.OK, await ConfigStatusAsync(browser));
    }

    [TestMethod]
    public async Task OnesOwnIsSetUpOnMyAccountAndTurnedOffWithPasswordAndCode()
    {
        using var setup = await _admin.PostAsync($"{V1}/me/second-step", null, Token);
        var secret = Base32.Decode(
            (await setup.Content.ReadFromJsonAsync<JsonObject>(Token))!["secret"]!.GetValue<string>()
        )!;
        var step = Totp.StepOf(DateTimeOffset.UtcNow);
        using var confirmed = await _admin.PostAsJsonAsync(
            $"{V1}/me/second-step/confirm",
            new SecondStepCode(Totp.Code(secret, step)),
            Token
        );
        var status = await _admin.GetFromJsonAsync<SecondStepStatus>($"{V1}/me/second-step", Json, Token);
        using var wrongPassword = await _admin.PostAsJsonAsync(
            $"{V1}/me/second-step/off",
            new SecondStepOff("not-it", Totp.Code(secret, step + 1)),
            Token
        );
        using var off = await _admin.PostAsJsonAsync(
            $"{V1}/me/second-step/off",
            new SecondStepOff(ApiClients.AdminPassword, Totp.Code(secret, step + 1)),
            Token
        );

        Assert.HasCount(
            SecondSteps.RecoveryCodeCount,
            (await confirmed.Content.ReadFromJsonAsync<SecondStepConfirmed>(Json, Token))!.RecoveryCodes
        );
        Assert.IsTrue(status!.On);
        Assert.AreEqual(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, off.StatusCode);
    }

    /// <summary>Sam, of the Users group, with a second step on: its secret and recovery codes.</summary>
    private async Task<(UserInfo Sam, byte[] Secret, IReadOnlyList<string> Codes)> SamWithASecondStepAsync()
    {
        var sam = await CreateUserAsync(
            _admin,
            "sam",
            [(await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id],
            Token
        );
        var steps = _factory.Services.GetRequiredService<SecondSteps>();
        var secret = Base32.Decode((await steps.BeginAsync(sam.Id, "sam", Token))!.Secret)!;
        var codes = (await steps.ConfirmAsync(sam.Id, Totp.Code(secret, Totp.StepOf(DateTimeOffset.UtcNow)), Token))!;
        return (sam, secret, codes);
    }

    private HttpClient Browser()
    {
        var client = ApiClients.CreateFrom(_factory, "198.51.100.30");
        _disposables.Add(client);
        return client;
    }

    private async Task<JsonObject> SignInAsync(HttpClient browser, string password = "sam-password")
    {
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest("sam", password),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode, await answer.Content.ReadAsStringAsync(Token));
        return (await answer.Content.ReadFromJsonAsync<JsonObject>(Token))!;
    }

    private Task<HttpResponseMessage> CodeAsync(HttpClient browser, string ticket, string code) =>
        browser.PostAsJsonAsync($"{V1}/session/second-step", new SecondStepInput(ticket, code), Token);

    private async Task<HttpStatusCode> ConfigStatusAsync(HttpClient browser)
    {
        using var answer = await browser.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }
}
