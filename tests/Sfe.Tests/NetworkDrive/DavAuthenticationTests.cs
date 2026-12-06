using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// Who may use the network drive (agents/docs/features/webdav-server-security.md): Basic with the account's name and
/// an access token, or Bearer; never the account's password nor a session cookie; wrong tokens throttled as bearers
/// are; the space's switch, the right <c>files.webdav</c>, the token's space, Local mode; the second step doesn't
/// apply to tokens.
/// </summary>
[TestClass]
public sealed class DavAuthenticationTests : DavTestBase
{
    [TestMethod]
    public async Task BasicWithATokenAndBearerSignInAndNothingElseDoes()
    {
        var world = await WorldAsync(Factory());
        var bearer = Keep(Bearer(world.Factory, world.Secret, "192.0.2.21"));

        using var basic = await PropfindAsync(Drive(world), world.At(), "0");
        using var upperName = await PropfindAsync(Drive(world.Factory, "ADMIN", world.Secret), world.At(), "0");
        using var withBearer = await PropfindAsync(bearer, world.At(), "0");
        using var password = await PropfindAsync(
            Drive(world.Factory, ApiClients.AdminName, ApiClients.AdminPassword),
            world.At(),
            "0"
        );
        using var otherName = await PropfindAsync(Drive(world.Factory, "bob", world.Secret), world.At(), "0");
        using var nothing = await PropfindAsync(Keep(world.Factory.CreateClient()), world.At(), "0");

        Assert.AreEqual((HttpStatusCode)207, basic.StatusCode);
        Assert.AreEqual((HttpStatusCode)207, upperName.StatusCode, "The name's case is ignored");
        Assert.AreEqual((HttpStatusCode)207, withBearer.StatusCode);
        foreach (var refused in new[] { password, otherName, nothing })
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, refused.StatusCode);
            Assert.AreEqual(
                "Basic realm=\"SFE\", charset=\"UTF-8\"",
                refused.Headers.WwwAuthenticate.Single().ToString()
            );
            Assert.IsFalse(refused.Headers.Contains("Set-Cookie"));
        }
    }

    [TestMethod]
    public async Task ASessionCookieAloneIsNeverTakenOnTheDrive()
    {
        var world = await WorldAsync(Factory());

        using var withCookie = await PropfindAsync(world.Admin, world.At(), "0");
        using var get = await world.Admin.GetAsync(world.At("RFile1.txt"), Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, withCookie.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, get.StatusCode);
    }

    [TestMethod]
    public async Task WrongTokensAreThrottledAsBearersAreAndNeverLogged()
    {
        var world = await WorldAsync(Factory());
        var wrong = world.Secret[..^4] + "AAAA";

        for (var i = 0; i < 5; i++)
            (await PropfindAsync(Drive(world.Factory, "admin", wrong, "192.0.2.50"), world.At(), "0")).Dispose();
        using var blocked = await PropfindAsync(Drive(world.Factory, "admin", world.Secret, "192.0.2.50"), world.At());
        using var blockedBearer = await Keep(Bearer(world.Factory, world.Secret, "192.0.2.50"))
            .GetAsync($"{V1}/config", Token);
        using var elsewhere = await PropfindAsync(Drive(world, "192.0.2.51"), world.At(), "0");
        using var notBase64 = await SendRawAsync(world, "Basic !!!", "192.0.2.52");

        Assert.AreEqual(HttpStatusCode.Unauthorized, blocked.StatusCode, "That address is refused the token a while");
        Assert.AreEqual(HttpStatusCode.Unauthorized, blockedBearer.StatusCode, "One count for the API and WebDAV");
        Assert.AreEqual((HttpStatusCode)207, elsewhere.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, notBase64.StatusCode);
        var log = await LogTextAsync(world.Factory);
        StringAssert.Contains(log, "192.0.2.50");
        Assert.DoesNotContain(world.Secret[20..], log);
        Assert.DoesNotContain(wrong[20..], log);
    }

    [TestMethod]
    public async Task RevokedTokensAndDisabledAccountsStopAtTheNextRequest()
    {
        var world = await WorldAsync(Factory());
        var (bob, secret, users) = await UserWithDriveAsync(world, "bob");
        var drive = Drive(world.Factory, "bob", secret);
        using (var before = await PropfindAsync(drive, world.At(), "0"))
            Assert.AreEqual((HttpStatusCode)207, before.StatusCode);

        var disabled = new UserInput("bob", Disabled: true, GroupIds: [users.Id]);
        using (var disabling = await world.Admin.PutAsJsonAsync($"{V1}/access/users/{bob.Id}", disabled, Json, Token))
            Assert.AreEqual(HttpStatusCode.OK, disabling.StatusCode);
        using var ofDisabled = await PropfindAsync(drive, world.At(), "0");
        var tokens = world.Factory.Services.GetRequiredService<AccessTokens>();
        var own = await tokens.ListAsync(world.AdminId, Token);
        using (var revoking = await world.Admin.DeleteAsync($"{V1}/me/tokens/{own[0].Id}", Token))
            Assert.AreEqual(HttpStatusCode.NoContent, revoking.StatusCode);
        using var ofRevoked = await PropfindAsync(Drive(world), world.At(), "0");

        Assert.AreEqual(HttpStatusCode.Unauthorized, ofDisabled.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, ofRevoked.StatusCode);
    }

    [TestMethod]
    public async Task TheRightTheSwitchAndTheTokensSpaceDecideWhichSpacesAnswer()
    {
        var world = await WorldAsync(Factory());
        var users = await GroupAsync(world.Admin, BuiltInGroup.Users, Token);
        var carol = await CreateUserAsync(world.Admin, "carol", [users.Id], Token);
        var carolToken = await CreateAsync(world.Factory, carol.Id, new("Carol's"), Token);
        var carolDrive = Drive(world.Factory, "carol", carolToken.Secret);
        using var withoutRight = await PropfindAsync(carolDrive, world.At());
        var root = await MultiStatusAsync(carolDrive, "/dav/");
        var narrowed = await CreateAsync(world.Factory, world.AdminId, new("Browse", Rights: [Rights.Browse]), Token);
        var (_, bobSecret, _) = await UserWithDriveAsync(world, "bob");

        using var given = await PropfindAsync(Drive(world.Factory, "bob", bobSecret), world.At(), "0");
        using var tokenWithout = await PropfindAsync(Drive(world.Factory, "admin", narrowed.Secret), world.At());
        using var unknown = await PropfindAsync(Drive(world), "/dav/nowhere/");

        Assert.AreEqual(HttpStatusCode.Forbidden, withoutRight.StatusCode, "Users don't get files.webdav by default");
        Assert.AreEqual((HttpStatusCode)207, given.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, tokenWithout.StatusCode, "The token's own list of rights");
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);
        CollectionAssert.AreEqual(new[] { "/dav/" }, Hrefs(root), "The root lists only spaces the caller may use");
    }

    [TestMethod]
    public async Task ASpaceWithWebDavOffAnswersAsMissing()
    {
        var factory = ApiClients.CreateFactory(Library);
        Keep(factory);
        var world = await WorldAsync(factory);

        using var off = await PropfindAsync(Drive(world), world.At(), "0");
        var root = await MultiStatusAsync(Drive(world), "/dav/");

        Assert.AreEqual(HttpStatusCode.NotFound, off.StatusCode);
        CollectionAssert.AreEqual(new[] { "/dav/" }, Hrefs(root));
    }

    [TestMethod]
    public async Task ALocalServerTakesItsAdministratorsTokensFromItsOwnComputerOnly()
    {
        var factory = Factory(settings => settings.Remove(ServerModes.Key));
        var world = await WorldAsync(factory);
        world.Admin.DefaultRequestHeaders.Add(ApiClients.AddressHeader, "127.0.0.1");
        var (_, bobSecret, _) = await UserWithDriveAsync(world, "bob");

        using var local = await PropfindAsync(Drive(world, "127.0.0.1"), world.At(), "0");
        using var remote = await PropfindAsync(Drive(world, "192.0.2.9"), world.At(), "0");
        using var notAdmin = await PropfindAsync(Drive(world.Factory, "bob", bobSecret, "127.0.0.1"), world.At(), "0");

        Assert.AreEqual((HttpStatusCode)207, local.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, remote.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, notAdmin.StatusCode);
    }

    [TestMethod]
    public async Task ARequiredSecondStepDoesNotConcernTokens()
    {
        var world = await WorldAsync(Factory(settings => settings["Sfe:Security:RequireSecondStep"] = "Everyone"));

        using var blockedSession = await world.Admin.GetAsync($"{V1}/tags", Token);
        using var drive = await PropfindAsync(Drive(world), world.At(), "0");

        Assert.AreEqual(HttpStatusCode.Forbidden, blockedSession.StatusCode, "The session must turn it on first");
        Assert.AreEqual((HttpStatusCode)207, drive.StatusCode);
    }

    [TestMethod]
    public async Task AnotherSpaceThanTheTokensAnswersAsMissing()
    {
        var world = await WorldAsync(Factory());
        var root = Directory.CreateDirectory(Library.FullPath("Second")).FullName;
        using var made = await world.Admin.PostAsJsonAsync(
            $"{V1}/tenants",
            new TenantInput("Second", Root: root),
            Json,
            Token
        );
        var second = (await made.Content.ReadFromJsonAsync<TenantDetails>(Json, Token))!;
        var firstOnly = await CreateAsync(world.Factory, world.AdminId, new("First", TenantId: null), Token);
        var secondOnly = await CreateAsync(world.Factory, world.AdminId, new("Second", TenantId: second.Id), Token);

        var everywhere = await MultiStatusAsync(Drive(world.Factory, "admin", firstOnly.Secret), "/dav/");
        var limited = await MultiStatusAsync(Drive(world.Factory, "admin", secondOnly.Secret), "/dav/");
        using var outside = await PropfindAsync(Drive(world.Factory, "admin", secondOnly.Secret), world.At(), "0");

        CollectionAssert.AreEquivalent(
            new[] { "/dav/", $"/dav/{world.Slug}/", $"/dav/{second.Slug}/" },
            Hrefs(everywhere)
        );
        CollectionAssert.AreEqual(new[] { "/dav/", $"/dav/{second.Slug}/" }, Hrefs(limited));
        Assert.AreEqual(HttpStatusCode.NotFound, outside.StatusCode);
    }

    private async Task<HttpResponseMessage> SendRawAsync(DavWorld world, string authorization, string address)
    {
        var client = Keep(world.Factory.CreateClient());
        client.DefaultRequestHeaders.Add(ApiClients.AddressHeader, address);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        return await PropfindAsync(client, world.At(), "0");
    }
}
