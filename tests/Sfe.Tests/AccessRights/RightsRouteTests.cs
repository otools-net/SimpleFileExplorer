using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.AccessRights;

/// <summary>
/// Rights: groups, guests and visitors, rights switched off by the server, external players' links, server and library
/// administrators, through HTTP.
/// </summary>
[TestClass]
public sealed class RightsRouteTests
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
    public async Task UsersOnlyGetTheRightsOfTheirGroups()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var users = await GroupAsync(admin, BuiltInGroup.Users);
        await CreateUserAsync(admin, new UserInput("alice", Password: "alice-password", GroupIds: [users.Id]));
        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", Token);

        var config = await GetAsync<ClientConfig>(alice, $"{V1}/config");
        using var browse = await alice.GetAsync($"{V1}/browse", Token);
        using var scan = await alice.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);
        using var settings = await alice.GetAsync($"{V1}/settings", Token);
        using var accounts = await alice.GetAsync($"{V1}/access/users", Token);
        using var tag = await alice.PostAsJsonAsync($"{V1}/tags", new TagInputLike("Holiday"), Token);

        CollectionAssert.AreEquivalent(
            RightCatalog.All.Where(r => r.DefaultGroups.Contains(BuiltInGroup.Users)).Select(r => r.Id).ToList(),
            config.Rights.ToList()
        );
        Assert.IsNull(config.RootPath);
        Assert.AreEqual(HttpStatusCode.OK, browse.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, scan.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, settings.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, accounts.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, tag.StatusCode);
    }

    [TestMethod]
    public async Task GuestsNeverGetRightsThatChangeSomething()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var guests = await GroupAsync(admin, BuiltInGroup.Guests);
        var administrators = await GroupAsync(admin, BuiltInGroup.Administrators);

        using var refused = await admin.PutAsJsonAsync(
            $"{V1}/access/groups/{guests.Id}",
            new GroupInput(guests.Name, Rights: [.. guests.Rights, Rights.ManageTags]),
            Json,
            Token
        );
        // A guest account in the Administrators group still only gets what guests may have.
        await CreateUserAsync(
            admin,
            new UserInput("kids", Password: "kids-password", Kind: UserKind.Guest, GroupIds: [administrators.Id])
        );
        var kids = await ApiClients.SignInAsync(factory, "kids", "kids-password", Token);
        var config = await GetAsync<ClientConfig>(kids, $"{V1}/config");
        using var scan = await kids.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);
        using var guestAdmin = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("bad", Password: "bad-password", Kind: UserKind.Guest, IsServerAdmin: true),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        CollectionAssert.AreEquivalent(
            RightCatalog.All.Where(r => r.GuestAllowed).Select(r => r.Id).ToList(),
            config.Rights.ToList()
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, scan.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, guestAdmin.StatusCode);
    }

    [TestMethod]
    public async Task VisitorsBrowseOnlyLibrariesOpenToGuests()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var visitor = Client(factory);

        using var closed = await visitor.GetAsync($"{V1}/config", Token);
        var before = await GetAsync<SessionInfo>(visitor, $"{V1}/session");
        using (
            var open = await admin.PutAsJsonAsync(
                $"{V1}/access/tenant/guest-access",
                new GuestAccessChange(true),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        }

        var after = await GetAsync<SessionInfo>(visitor, $"{V1}/session");
        var config = await GetAsync<ClientConfig>(visitor, $"{V1}/config");
        using var file = await visitor.GetAsync($"{V1}/files/raw/Media/photo.jpg", Token);
        using var download = await visitor.GetAsync($"{V1}/files/raw/Media/photo.jpg?download=true", Token);
        using var scan = await visitor.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, closed.StatusCode);
        Assert.IsEmpty(before.GuestTenants);
        Assert.AreEqual("library", after.GuestTenants.Single().Slug);
        Assert.IsTrue(after.CanBrowse);
        Assert.IsNull(config.User);
        CollectionAssert.AreEquivalent(
            RightCatalog.All.Where(r => r.DefaultGroups.Contains(BuiltInGroup.Guests)).Select(r => r.Id).ToList(),
            config.Rights.ToList()
        );
        Assert.AreEqual(HttpStatusCode.OK, file.StatusCode);
        Assert.AreNotEqual(HttpStatusCode.OK, download.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, scan.StatusCode);
    }

    [TestMethod]
    public async Task TheServerCanForbidVisitorsWithoutAnAccount()
    {
        var factory = Factory(settings => settings["Sfe:Security:AnonymousGuests"] = "false");
        var admin = await ApiClients.SetUpAsync(factory, Token);
        using (await admin.PutAsJsonAsync($"{V1}/access/tenant/guest-access", new GuestAccessChange(true), Token)) { }

        using var config = await Client(factory).GetAsync($"{V1}/config", Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, config.StatusCode);
    }

    [TestMethod]
    public async Task RightsDisabledByTheServerAreRefusedEvenToAdministrators()
    {
        var factory = Factory(settings => settings["Sfe:Rights:Disabled:0"] = "tracking.*");
        var admin = await ApiClients.SetUpAsync(factory, Token);

        using var duplicates = await admin.GetAsync($"{V1}/duplicates", Token);
        var config = await GetAsync<ClientConfig>(admin, $"{V1}/config");
        var catalog = await GetAsync<RightsCatalogInfo>(admin, $"{V1}/access/rights");

        Assert.AreEqual(HttpStatusCode.Forbidden, duplicates.StatusCode);
        Assert.IsFalse(config.Rights.Any(r => r.StartsWith("tracking.", StringComparison.Ordinal)));
        CollectionAssert.Contains(catalog.DisabledByServer.ToList(), Rights.RemoveDuplicates);
    }

    [TestMethod]
    public async Task TheServerCanSwitchOffEveryRightThatChangesFiles()
    {
        var factory = Factory(settings => settings["Sfe:Rights:Disabled:0"] = RightCatalog.FileWriteSelector);
        var admin = await ApiClients.SetUpAsync(factory, Token);

        var config = await GetAsync<ClientConfig>(admin, $"{V1}/config");
        var catalog = await GetAsync<RightsCatalogInfo>(admin, $"{V1}/access/rights");

        CollectionAssert.AreEquivalent(
            new[]
            {
                Rights.EditImages,
                Rights.RemoveDuplicates,
                Rights.CreateFolders,
                Rights.RenameFiles,
                Rights.DeleteFiles,
                Rights.DeletePermanently,
                Rights.MoveFiles,
                Rights.CopyFiles,
                Rights.UploadFiles,
                Rights.CreateFiles,
                Rights.ExtractFiles,
                Rights.CompressFiles,
            },
            catalog.DisabledByServer.ToList()
        );
        CollectionAssert.DoesNotContain(config.Rights.ToList(), Rights.EditImages);
        CollectionAssert.Contains(config.Rights.ToList(), Rights.AssignTags);
        Assert.AreEqual(FolderLevel.Write, catalog.Rights.Single(r => r.Id == Rights.EditImages).AtFolder);
        Assert.AreEqual(RightKind.Write, catalog.Rights.Single(r => r.Id == Rights.AssignTags).Kind);
    }

    [TestMethod]
    public async Task TheServerCanBeMadeReadOnly()
    {
        var factory = Factory(settings => settings["Sfe:Rights:Disabled:0"] = RightCatalog.WriteSelector);
        var admin = await ApiClients.SetUpAsync(factory, Token);

        var config = await GetAsync<ClientConfig>(admin, $"{V1}/config");
        using var tag = await admin.PostAsJsonAsync(
            $"{V1}/file-tags",
            new { paths = Array.Empty<string>(), add = Array.Empty<int>() },
            Token
        );

        Assert.IsTrue(
            config.Rights.All(r => RightCatalog.Find(r)!.Kind == RightKind.Read),
            string.Join(", ", config.Rights)
        );
        CollectionAssert.Contains(config.Rights.ToList(), Rights.Browse);
        Assert.AreEqual(HttpStatusCode.Forbidden, tag.StatusCode);
    }

    [TestMethod]
    public async Task ExternalPlayerLinksWorkWithoutSignInUntilRevoked()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);

        using var created = await admin.PostAsJsonAsync(
            $"{V1}/files/links",
            new FileLinkRequest("Media/Episode 2.mkv"),
            Token
        );
        var link = (await created.Content.ReadFromJsonAsync<FileLink>(Json, Token))!;
        using var missing = await admin.PostAsJsonAsync(
            $"{V1}/files/links",
            new FileLinkRequest("Media/nothing.mkv"),
            Token
        );
        var player = Client(factory);
        using var whole = await player.GetAsync("/" + link.Url, Token);
        using var range = new HttpRequestMessage(HttpMethod.Get, "/" + link.Url)
        {
            Headers = { Range = new RangeHeaderValue(0, 99) },
        };
        using var part = await player.SendAsync(range, Token);
        var token = link.Url.Split('/')[3];
        using var forged = await player.GetAsync(
            "/" + link.Url.Replace(token, token[..^2] + (token[^2] == 'A' ? "BB" : "AA")),
            Token
        );
        using (
            await admin.PutAsJsonAsync(
                $"{V1}/session/password",
                new PasswordChange(ApiClients.AdminPassword, "new-password-1"),
                Token
            )
        ) { }
        using var revoked = await player.GetAsync("/" + link.Url, Token);

        Assert.AreEqual(HttpStatusCode.OK, created.StatusCode);
        StringAssert.EndsWith(link.Url, "/Episode%202.mkv");
        Assert.IsGreaterThan(DateTimeOffset.UtcNow.AddMinutes(300), link.Expires);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, whole.StatusCode);
        Assert.HasCount(200 * 1024, await whole.Content.ReadAsByteArrayAsync(Token));
        Assert.AreEqual(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, forged.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, revoked.StatusCode);
    }

    [TestMethod]
    public async Task TheLastServerAdministratorStays()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var self = (await GetAsync<SessionInfo>(admin, $"{V1}/session")).User!;

        using var demoted = await admin.PutAsJsonAsync(
            $"{V1}/access/users/{self.Id}",
            new UserInput(self.UserName, IsServerAdmin: false),
            Json,
            Token
        );
        using var deleted = await admin.DeleteAsync($"{V1}/access/users/{self.Id}", Token);

        Assert.AreEqual(HttpStatusCode.Conflict, demoted.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, deleted.StatusCode);
    }

    [TestMethod]
    public async Task LibraryAdministratorsOnlyManageTheirLibrarysAccounts()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var administrators = await GroupAsync(admin, BuiltInGroup.Administrators);
        var users = await GroupAsync(admin, BuiltInGroup.Users);
        await CreateUserAsync(
            admin,
            new UserInput("manager", Password: "manager-password", GroupIds: [administrators.Id])
        );
        var manager = await ApiClients.SignInAsync(factory, "manager", "manager-password", Token);
        var self = (await GetAsync<SessionInfo>(admin, $"{V1}/session")).User!;

        using var created = await manager.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("bob", Password: "bob-password", IsServerAdmin: true, GroupIds: [users.Id]),
            Json,
            Token
        );
        var bob = (await created.Content.ReadFromJsonAsync<UserInfo>(Json, Token))!;
        using var noGroup = await manager.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("carol", Password: "carol-password"),
            Json,
            Token
        );
        using var serverSettings = await manager.GetAsync($"{V1}/settings?level=server", Token);
        using var libraryAdmin = await manager.PutAsJsonAsync(
            $"{V1}/access/users/{self.Id}",
            new UserInput("renamed", Disabled: true, GroupIds: []),
            Json,
            Token
        );
        var adminAfter = (await GetAsync<List<UserInfo>>(admin, $"{V1}/access/users?all=true")).Single(u =>
            u.Id == self.Id
        );

        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.IsFalse(bob.IsServerAdmin, "Only server administrators make server administrators");
        Assert.AreEqual(HttpStatusCode.BadRequest, noGroup.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, serverSettings.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, libraryAdmin.StatusCode);
        Assert.AreEqual(
            ApiClients.AdminName,
            adminAfter.UserName,
            "A server administrator's account is not the library's to change"
        );
        Assert.IsFalse(adminAfter.Disabled);
    }

    [TestMethod]
    public async Task LibraryAdministratorsOnlyPutTheirLibrarysAccountsInGroups()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var administrators = await GroupAsync(admin, BuiltInGroup.Administrators);
        var users = await GroupAsync(admin, BuiltInGroup.Users);
        await CreateUserAsync(
            admin,
            new UserInput("manager", Password: "manager-password", GroupIds: [administrators.Id])
        );
        var member = await CreateUserAsync(
            admin,
            new UserInput("member", Password: "member-password", GroupIds: [users.Id])
        );
        var outsider = await CreateUserAsync(admin, new UserInput("outsider", Password: "outsider-password"));
        users = await GroupAsync(admin, BuiltInGroup.Users);
        var manager = await ApiClients.SignInAsync(factory, "manager", "manager-password", Token);

        // Taken into a group, the account would belong to this library alone: its administrators could set its
        // password.
        using var pulledIn = await manager.PutAsJsonAsync(
            $"{V1}/access/groups/{users.Id}",
            new GroupInput(users.Name, MemberIds: [.. users.MemberIds, outsider.Id]),
            Json,
            Token
        );
        using var newGroup = await manager.PostAsJsonAsync(
            $"{V1}/access/groups",
            new GroupInput("Friends", MemberIds: [outsider.Id]),
            Json,
            Token
        );
        using var takenOver = await manager.PutAsJsonAsync(
            $"{V1}/access/users/{outsider.Id}",
            new UserInput("outsider", Password: "taken-over", GroupIds: [users.Id]),
            Json,
            Token
        );
        using var promoted = await manager.PutAsJsonAsync(
            $"{V1}/access/groups/{administrators.Id}",
            new GroupInput(
                administrators.Name,
                MemberIds: [.. (await GroupAsync(admin, BuiltInGroup.Administrators)).MemberIds, member.Id]
            ),
            Json,
            Token
        );
        var outsiderAfter = (await GetAsync<List<UserInfo>>(admin, $"{V1}/access/users?all=true")).Single(u =>
            u.Id == outsider.Id
        );
        using var byServerAdmin = await admin.PutAsJsonAsync(
            $"{V1}/access/groups/{users.Id}",
            new GroupInput(users.Name, MemberIds: [.. users.MemberIds, outsider.Id]),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, pulledIn.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, newGroup.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, takenOver.StatusCode);
        Assert.IsEmpty(outsiderAfter.Groups, "The account stayed out of the library");
        Assert.AreEqual(
            HttpStatusCode.OK,
            promoted.StatusCode,
            "Accounts of the library still move between its groups"
        );
        Assert.AreEqual(HttpStatusCode.OK, byServerAdmin.StatusCode, "Server administrators add any account");
    }

    [TestMethod]
    [DataRow("Family Photos (2020)", "family-photos-2020")]
    [DataRow("Películas", "peliculas")]
    [DataRow("Фильмы", "library")]
    [DataRow("--a--b--", "a-b")]
    public void LibrarySlugsAreMadeFromTheirNames(string name, string slug) =>
        Assert.AreEqual(slug, NewTenants.Slugify(name));

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }

    private HttpClient Client(WebApplicationFactory<Program> factory)
    {
        var client = ApiClients.Create(factory);
        _disposables.Add(client);
        return client;
    }

    private async Task<GroupInfo> GroupAsync(HttpClient admin, BuiltInGroup builtIn) =>
        (await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups")).Single(g => g.BuiltIn == builtIn);

    private async Task<UserInfo> CreateUserAsync(HttpClient admin, UserInput input)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(Json, Token))!;
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }

    /// <summary>The body of <c>POST /api/tags</c>.</summary>
    private sealed record TagInputLike(string Name);
}
