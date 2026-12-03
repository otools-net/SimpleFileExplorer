using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Weak passwords refused when set, through the routes (audit B3): accounts made or changed by an administrator, one's
/// own, an administrator's longer minimum; passwords set before still sign in and are told weak.
/// </summary>
[TestClass]
public sealed class PasswordRuleRouteTests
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
    public async Task ACommonPasswordOrTheNameIsRefusedForANewAccount()
    {
        var users = await GroupAsync(BuiltInGroup.Users);

        using var common = await CreateAsync("dana", "qwertyuiop", users);
        using var named = await CreateAsync("dana-the-hiker", "Dana-The-Hiker", users);
        using var fine = await CreateAsync("dana", "tent-at-dusk", users);

        StringAssert.Contains(await ErrorAsync(common), "most used");
        StringAssert.Contains(await ErrorAsync(named), "account's name");
        Assert.AreEqual(HttpStatusCode.Created, fine.StatusCode);
    }

    [TestMethod]
    public async Task AnAdministratorNeedsTheLongerMinimum()
    {
        var administrators = await GroupAsync(BuiltInGroup.Administrators);
        var users = await GroupAsync(BuiltInGroup.Users);

        using var shortAdmin = await CreateAsync("erin", "hut-at-dusk", administrators);
        using var shortUser = await CreateAsync("erin", "hut-at-dusk", users);
        var erin = (await shortUser.Content.ReadFromJsonAsync<UserInfo>(Json, Token))!;
        using var madeAdmin = await _admin.PutAsJsonAsync(
            $"{V1}/access/users/{erin.Id}",
            new UserInput("erin", Password: "hut-at-dusk", GroupIds: [administrators]),
            Json,
            Token
        );

        StringAssert.Contains(await ErrorAsync(shortAdmin), "at least 12");
        Assert.AreEqual(HttpStatusCode.Created, shortUser.StatusCode);
        StringAssert.Contains(await ErrorAsync(madeAdmin), "at least 12");
    }

    [TestMethod]
    public async Task OnesOwnNewPasswordIsCheckedToo()
    {
        using var common = await _admin.PutAsJsonAsync(
            $"{V1}/session/password",
            new PasswordChange(ApiClients.AdminPassword, "unbelievable"),
            Token
        );

        StringAssert.Contains(await ErrorAsync(common), "most used");
    }

    [TestMethod]
    public async Task AWeakPasswordSetBeforeStillSignsInAndIsTold()
    {
        var users = await GroupAsync(BuiltInGroup.Users);
        using (var made = await CreateAsync("finn", "a-long-enough-one", users))
            Assert.AreEqual(HttpStatusCode.Created, made.StatusCode);
        await SetHashAsync("finn", "qwertyuiop");

        var weak = await SignInAsync("finn", "qwertyuiop");
        await SetHashAsync("finn", "a-long-enough-one");
        var strong = await SignInAsync("finn", "a-long-enough-one");

        Assert.IsTrue(weak["passwordWeak"]!.GetValue<bool>());
        Assert.IsFalse(strong["passwordWeak"]!.GetValue<bool>());
    }

    private async Task<int> GroupAsync(BuiltInGroup builtIn) =>
        (await _admin.GetFromJsonAsync<List<GroupInfo>>($"{V1}/access/groups", Json, Token))!
            .Single(g => g.BuiltIn == builtIn)
            .Id;

    private Task<HttpResponseMessage> CreateAsync(string name, string password, int group) =>
        _admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput(name, Password: password, GroupIds: [group]),
            Json,
            Token
        );

    /// <summary>A password set before the rules: written as it is, past the routes.</summary>
    private async Task SetHashAsync(string userName, string password)
    {
        var factory = _factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await factory.CreateDbContextAsync(Token);
        var user = await db.Users.SingleAsync(u => u.UserName == userName, Token);
        user.PasswordHash = PasswordHashing.Hash(password);
        await db.SaveChangesAsync(Token);
    }

    private async Task<JsonObject> SignInAsync(string userName, string password)
    {
        using var client = ApiClients.Create(_factory);
        using var answer = await client.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(userName, password),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode, await answer.Content.ReadAsStringAsync(Token));
        return (await answer.Content.ReadFromJsonAsync<JsonObject>(Token))!;
    }

    private async Task<string> ErrorAsync(HttpResponseMessage answer)
    {
        Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode);
        return JsonNode.Parse(await answer.Content.ReadAsStringAsync(Token))!["errors"]!["password"]![
            0
        ]!.GetValue<string>();
    }
}
