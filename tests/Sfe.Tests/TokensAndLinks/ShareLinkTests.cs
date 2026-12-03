using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.TokensAndLinks;

/// <summary>
/// Share links (external player links) listed and revoked (audit B9, <see cref="ShareLinkStore"/>): one by one by their
/// maker, all of an account's by its administrators; links made before the rows still work until they expire.
/// </summary>
[TestClass]
public sealed class ShareLinkTests
{
    private const string Movie = "Media/Episode 2.mkv";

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
        _factory = ApiClients.CreateFactory(_library);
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
    public async Task AMakerListsItsLinksAndRevokesOne()
    {
        var first = await LinkAsync(_admin);
        var second = await LinkAsync(_admin);

        var listed = await ListAsync(_admin, $"{V1}/me/share-links");
        using var revoked = await _admin.DeleteAsync($"{V1}/me/share-links/{listed.Links[1].Id}", Token);
        using var again = await _admin.DeleteAsync($"{V1}/me/share-links/{listed.Links[1].Id}", Token);

        Assert.HasCount(2, listed.Links);
        Assert.AreEqual(Movie, listed.Links[0].Path);
        Assert.AreEqual(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, again.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, await PlayAsync(first), "The older, revoked");
        Assert.AreEqual(HttpStatusCode.OK, await PlayAsync(second));
        Assert.HasCount(1, (await ListAsync(_admin, $"{V1}/me/share-links")).Links);
    }

    [TestMethod]
    public async Task AnotherAccountCantRevokeThemButItsAdministratorRevokesAll()
    {
        var users = (await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id;
        var sam = await CreateUserAsync(_admin, "sam", [users], Token);
        await CreateUserAsync(_admin, "robin", [users], Token);
        var samsBrowser = Keep(await ApiClients.SignInAsync(_factory, "sam", "sam-password", Token));
        var robinsBrowser = Keep(await ApiClients.SignInAsync(_factory, "robin", "robin-password", Token));
        var link = await LinkAsync(samsBrowser);
        var id = (await ListAsync(samsBrowser, $"{V1}/me/share-links")).Links.Single().Id;

        using var robins = await robinsBrowser.DeleteAsync($"{V1}/me/share-links/{id}", Token);
        var stillWorks = await PlayAsync(link);
        var seenByAdmin = await ListAsync(_admin, $"{V1}/access/users/{sam.Id}/share-links");
        using var all = await _admin.DeleteAsync($"{V1}/access/users/{sam.Id}/share-links", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, robins.StatusCode, "Not robin's link");
        Assert.AreEqual(HttpStatusCode.OK, stillWorks);
        Assert.HasCount(1, seenByAdmin.Links);
        Assert.AreEqual(1, await all.Content.ReadFromJsonAsync<int>(Token));
        Assert.AreEqual(HttpStatusCode.Forbidden, await PlayAsync(link));
    }

    [TestMethod]
    public async Task ALinkMadeBeforeTheRowsWorksUntilItExpires()
    {
        // A token as 2.0's: no row id.
        var admin = (await _factory.Services.GetRequiredService<AccessService>().GetUsersAsync(null, Token)).Single();
        var user = (await _factory.Services.GetRequiredService<AccessService>().GetSessionUserAsync(admin.Id, Token))!;
        var tenant = admin.Groups[0].TenantId;
        var old = _factory.Services.GetRequiredService<FileLinks>().Create(tenant, user, Movie, TimeSpan.FromHours(1));

        Assert.AreEqual(HttpStatusCode.OK, await PlayAsync(old));
    }

    [TestMethod]
    public async Task ExpiredRowsAreSweptADayLater()
    {
        var store = _factory.Services.GetRequiredService<ShareLinkStore>();
        var admin = (await _factory.Services.GetRequiredService<AccessService>().GetUsersAsync(null, Token)).Single();
        var tenant = admin.Groups[0].TenantId;
        await store.CreateAsync(tenant, admin.Id, Movie, DateTime.UtcNow.AddDays(-2), Token);
        await store.CreateAsync(tenant, admin.Id, Movie, DateTime.UtcNow.AddHours(1), Token);

        var swept = await store.SweepAsync(Token);

        Assert.AreEqual(1, swept);
        Assert.HasCount(1, (await store.ListAsync(admin.Id, null, Token)).Links);
    }

    private async Task<FileLink> LinkAsync(HttpClient client)
    {
        using var made = await client.PostAsJsonAsync($"{V1}/files/links", new FileLinkRequest(Movie), Token);
        Assert.AreEqual(HttpStatusCode.OK, made.StatusCode, await made.Content.ReadAsStringAsync(Token));
        return (await made.Content.ReadFromJsonAsync<FileLink>(Json, Token))!;
    }

    private async Task<ShareLinkPage> ListAsync(HttpClient client, string url) =>
        (await client.GetFromJsonAsync<ShareLinkPage>(url, Json, Token))!;

    private async Task<HttpStatusCode> PlayAsync(FileLink link)
    {
        using var player = ApiClients.Create(_factory);
        using var answer = await player.GetAsync("/" + link.Url, Token);
        return answer.StatusCode;
    }

    private HttpClient Keep(HttpClient client)
    {
        _disposables.Add(client);
        return client;
    }
}
