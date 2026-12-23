using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// What the tests of the network drive (WebDAV, agents/docs/features/webdav-server.md) share: a server with WebDAV on
/// in its first space, its administrator, accounts and their tokens, WebDAV clients signing in with Basic (the
/// account's name and a token) from an address of their own, and a look at the log.
/// </summary>
public abstract class DavTestBase
{
    protected static readonly XNamespace D = "DAV:";

    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void InitializeLibrary() => Library = new TestLibrary();

    [TestCleanup]
    public void CleanupLibrary()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        Library.Dispose();
    }

    /// <summary>A server with WebDAV on in its spaces, and more settings.</summary>
    protected WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(Library, settings =>
        {
            settings["Sfe:WebDav:Enabled"] = "true";
            configure?.Invoke(settings);
        });
        _disposables.Add(factory);
        return factory;
    }

    /// <summary>
    /// The server administrator's client, id, the first space's slug, and a token of the administrator.
    /// </summary>
    protected async Task<DavWorld> WorldAsync(WebApplicationFactory<Program> factory)
    {
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var session = await GetAsync<SessionInfo>(admin, $"{V1}/session", Token);
        var token = await CreateAsync(factory, session.User!.Id, new("Laptop"), Token);
        return new DavWorld(factory, admin, session.User.Id, session.Tenant!.Slug, token.Secret);
    }

    /// <summary>A WebDAV client signing in as <paramref name="user"/> with <paramref name="secret"/> (Basic).</summary>
    protected HttpClient Drive(
        WebApplicationFactory<Program> factory,
        string user,
        string secret,
        string address = "192.0.2.20"
    )
    {
        var client = Keep(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{secret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);
        client.DefaultRequestHeaders.Add(ApiClients.AddressHeader, address);
        return client;
    }

    /// <summary>The administrator's WebDAV client.</summary>
    protected HttpClient Drive(DavWorld world, string address = "192.0.2.20") =>
        Drive(world.Factory, ApiClients.AdminName, world.Secret, address);

    /// <summary>A PROPFIND of <paramref name="url"/>, with a Depth header unless null.</summary>
    protected async Task<HttpResponseMessage> PropfindAsync(
        HttpClient client,
        string url,
        string? depth = "1",
        string? body = null
    )
    {
        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), url);
        if (depth is not null)
            request.Headers.Add("Depth", depth);
        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
        return await client.SendAsync(request, Token);
    }

    /// <summary>A PROPFIND answering 207, its document.</summary>
    protected async Task<XDocument> MultiStatusAsync(
        HttpClient client,
        string url,
        string? depth = "1",
        string? body = null
    )
    {
        using var response = await PropfindAsync(client, url, depth, body);
        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.AreEqual((HttpStatusCode)207, response.StatusCode, text);
        return XDocument.Parse(text);
    }

    /// <summary>The hrefs of a multistatus document, decoded.</summary>
    protected static List<string> Hrefs(XDocument document) =>
        [.. document.Descendants(D + "href").Select(href => Uri.UnescapeDataString(href.Value))];

    /// <summary>The response of a multistatus document whose href ends with <paramref name="end"/>.</summary>
    protected static XElement ResponseOf(XDocument document, string end) =>
        document
            .Descendants(D + "response")
            .Single(r => Uri.UnescapeDataString(r.Element(D + "href")!.Value).EndsWith(end, StringComparison.Ordinal));

    /// <summary>The value of a property found (200) in <paramref name="response"/>; null when it isn't.</summary>
    protected static XElement? Found(XElement response, XName name) =>
        response
            .Elements(D + "propstat")
            .Where(p => p.Element(D + "status")!.Value.Contains(" 200 ", StringComparison.Ordinal))
            .SelectMany(p => p.Element(D + "prop")!.Elements())
            .FirstOrDefault(p => p.Name == name);

    /// <summary>An account in the Users group of the first space, given <c>files.webdav</c>, and its token.</summary>
    protected async Task<(UserInfo User, string Secret, GroupInfo Users)> UserWithDriveAsync(
        DavWorld world,
        string name,
        AccessTokenDraft? draft = null
    )
    {
        var users = await GroupAsync(world.Admin, BuiltInGroup.Users, Token);
        await SetGroupRightsAsync(world.Admin, users, [.. users.Rights, Rights.WebDav]);
        var user = await CreateUserAsync(world.Admin, name, [users.Id], Token);
        var token = await CreateAsync(world.Factory, user.Id, draft ?? new("Phone"), Token);
        return (user, token.Secret, users);
    }

    /// <summary>Gives the group <paramref name="rights"/>.</summary>
    protected async Task SetGroupRightsAsync(HttpClient admin, GroupInfo group, IReadOnlyList<string> rights)
    {
        using var response = await admin.PutAsJsonAsync(
            $"{V1}/access/groups/{group.Id.ToString(CultureInfo.InvariantCulture)}",
            new GroupInput(group.Name, Rights: [.. rights.Distinct()]),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>A folder rule for a group.</summary>
    protected async Task SetRuleAsync(HttpClient admin, string path, int groupId, FolderLevel? level)
    {
        using var response = await admin.PutAsJsonAsync(
            $"{V1}/access/folder-rules",
            new FolderRuleChange(path, groupId, null, level),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>Every message of the server's log so far.</summary>
    protected async Task<string> LogTextAsync(WebApplicationFactory<Program> factory)
    {
        await factory.Services.GetRequiredService<AuditLogService>().FlushAsync(cancellationToken: Token);
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(Token);
        var entries = await db.LogEntries.Select(e => e.Message + " " + e.Exception).ToListAsync(Token);
        return string.Join("\n", entries);
    }

    protected T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }
}
