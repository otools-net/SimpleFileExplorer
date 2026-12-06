using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Setup, and what every route declares (its right, how folder rules apply, its rate limit) or needs (the request
/// header), through HTTP.
/// </summary>
[TestClass]
public sealed class AccessTests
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
    public async Task WithoutAUsableSetupCodeOnlyTheInstructionsWork()
    {
        // No code configured, and none can be made (its folder is a file): the page can only say how to set one.
        var blocker = Path.Combine(_library.BasePath, "not-a-folder");
        File.WriteAllText(blocker, "");
        var factory = Factory(settings =>
        {
            settings["Sfe:Setup:Code"] = "";
            settings["Sfe:Setup:CodeFile"] = Path.Combine(blocker, "setup-code.txt");
        });
        var client = Client(factory);

        var setup = await GetAsync<SetupInfo>(client, $"{V1}/setup");
        using var config = await client.GetAsync($"{V1}/config", Token);
        using var attempt = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput("", "admin", "admin-password"),
            Token
        );

        Assert.IsTrue(setup.Required);
        Assert.IsFalse(setup.CodeConfigured);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, config.StatusCode);
        StringAssert.Contains(await config.Content.ReadAsStringAsync(Token), RequestGuard.SetupRequiredType);
        Assert.AreEqual(HttpStatusCode.Conflict, attempt.StatusCode);
    }

    [TestMethod]
    public async Task ShortSetupCodesAreNotAccepted()
    {
        var client = Client(Factory(settings => settings["Sfe:Setup:Code"] = "short"));

        var setup = await GetAsync<SetupInfo>(client, $"{V1}/setup");
        using var attempt = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput("short", "admin", "admin-password"),
            Token
        );

        Assert.IsFalse(setup.CodeConfigured);
        Assert.IsTrue(setup.CodeTooShort);
        Assert.AreEqual(HttpStatusCode.Conflict, attempt.StatusCode);
    }

    [TestMethod]
    public async Task TheSetupNeedsTheCodeAndHappensOnce()
    {
        var factory = Factory();
        var client = Client(factory);

        using var wrong = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput("not-the-code-at-all", "admin", "admin-password"),
            Token
        );
        using var weak = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "short"),
            Token
        );
        using var done = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "admin-password", "The Admin", "Family media"),
            Token
        );
        var session = (await done.Content.ReadFromJsonAsync<SessionInfo>(Json, Token))!;
        using var again = await Client(factory)
            .PostAsJsonAsync($"{V1}/setup", new SetupInput(TestLibrary.SetupCode, "other", "other-password"), Token);
        var config = await GetAsync<ClientConfig>(client, $"{V1}/config");
        var accounts = await GetAsync<List<UserInfo>>(client, $"{V1}/access/users?all=true");

        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Token), "code");
        Assert.AreEqual(HttpStatusCode.BadRequest, weak.StatusCode);
        StringAssert.Contains(await weak.Content.ReadAsStringAsync(Token), "password");
        Assert.AreEqual(HttpStatusCode.OK, done.StatusCode);
        Assert.AreEqual("admin", session.User?.UserName);
        Assert.IsTrue(session.User!.IsServerAdmin);
        Assert.AreEqual("Family media", session.Tenant?.Name);
        Assert.IsFalse(session.SetupRequired);
        Assert.AreEqual(HttpStatusCode.Conflict, again.StatusCode);
        Assert.AreEqual("Family media", config.Tenant?.Name);
        CollectionAssert.IsSubsetOf(RightCatalog.All.Select(r => r.Id).ToList(), config.Rights.ToList());
        Assert.IsNotNull(accounts.Single().LastSignIn, "The setup signs the administrator in");
    }

    [TestMethod]
    public async Task RequestsChangingSomethingNeedTheRequestHeader()
    {
        var factory = Factory();
        var client = await ApiClients.SetUpAsync(factory, Token);
        client.DefaultRequestHeaders.Remove(RequestGuard.Header);

        using var refused = await client.PostAsJsonAsync($"{V1}/tags", new TagInputLike("Holiday"), Token);
        using var read = await client.GetAsync($"{V1}/config", Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Token), RequestGuard.Header);
        Assert.AreEqual(HttpStatusCode.OK, read.StatusCode);
    }

    [TestMethod]
    public async Task EveryRouteNamesARight()
    {
        var factory = Factory();
        Client(factory);

        var routes = factory
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e =>
                e.RoutePattern.RawText?.TrimStart('/') is { } path
                && (
                    path.StartsWith("api/", StringComparison.Ordinal)
                    || path.StartsWith("openapi", StringComparison.Ordinal)
                )
            )
            .ToList();
        var unnamed = routes
            .Where(e =>
                e.Metadata.GetMetadata<RightMetadata>() is null && e.Metadata.GetMetadata<IAllowAnonymous>() is null
            )
            .Select(e => e.RoutePattern.RawText)
            .ToList();
        var unknown = routes
            .SelectMany(e => e.Metadata.GetOrderedMetadata<RightMetadata>().SelectMany(m => m.AnyOf))
            .Where(right => RightCatalog.Find(right) is null)
            .Distinct()
            .ToList();

        Assert.IsGreaterThan(50, routes.Count);
        Assert.IsEmpty(unnamed, "Routes without a right: " + string.Join(", ", unnamed));
        Assert.IsEmpty(unknown, "Rights not in the catalog: " + string.Join(", ", unknown));
    }

    /// <summary>
    /// A route taking a path (a <c>path</c> or <c>paths</c> parameter, or a body with a <c>Path</c>, <c>Paths</c> or
    /// <c>Keep</c>) says how it applies the folder rules, or that its paths are the server's own folders.
    /// </summary>
    [TestMethod]
    public async Task EveryRouteTakingAPathSaysHowFolderRulesApply()
    {
        var factory = Factory();
        Client(factory);
        string[] pathNames = ["path", "paths", "keep"];

        var routes = factory
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.TrimStart('/').StartsWith("api/", StringComparison.Ordinal) == true)
            .Where(e =>
                e.Metadata.GetMetadata<System.Reflection.MethodInfo>() is { } handler
                && handler
                    .GetParameters()
                    .Any(p =>
                        (
                            pathNames.Contains(p.Name, StringComparer.OrdinalIgnoreCase)
                            && typeof(IEnumerable<char>).IsAssignableFrom(p.ParameterType)
                        )
                        // Request bodies are the app's records (HttpRequest and some services have a Path of their
                        // own).
                        || (
                            p.ParameterType.Namespace?.StartsWith("Otools.Net.Sfe.", StringComparison.Ordinal) == true
                            && p.ParameterType.GetMethod("<Clone>$") is not null
                            && p.ParameterType.GetProperties()
                                .Any(property =>
                                    pathNames.Contains(property.Name, StringComparer.OrdinalIgnoreCase)
                                    // A path is text, or a list of them: the [AsParameters] records of services
                                    // have a `Paths` of their own (LibraryPaths).
                                    && (
                                        property.PropertyType == typeof(string)
                                        || typeof(IEnumerable<string>).IsAssignableFrom(property.PropertyType)
                                    )
                                )
                        )
                    )
            )
            .ToList();
        var silent = routes
            .Where(e => e.Metadata.GetMetadata<FolderMetadata>() is null)
            .Select(e =>
                $"{string.Join('/', e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])} "
                + $"{e.RoutePattern.RawText}"
            )
            .ToList();

        Assert.IsGreaterThan(25, routes.Count);
        Assert.IsEmpty(
            silent,
            "Routes taking a path without FolderScoped or NotLibraryPaths: " + string.Join(", ", silent)
        );
    }

    [TestMethod]
    [DataRow("/api/v1/thumbnails/{**path}", RequestLimits.Media)]
    [DataRow("/api/v1/pictures/{**path}", RequestLimits.Media)]
    [DataRow($"{V1}/browse/covers", RequestLimits.Media)]
    [DataRow($"{V1}/streaming/probe", RequestLimits.Media)]
    [DataRow($"{V1}/streaming/play", RequestLimits.Media)]
    [DataRow($"{V1}/trickplay/states", RequestLimits.Media)]
    [DataRow("/api/v1/trickplay/files/{**path}", RequestLimits.Media)]
    [DataRow($"{V1}/search", RequestLimits.Search)]
    [DataRow($"{V1}/editor/images", RequestLimits.Upload)]
    public void ExpensiveRoutesAreLimitedPerCaller(string route, string policy)
    {
        var factory = Factory();
        Client(factory);

        // Every method of the route (the editor saves a copy with POST, over the picture with PUT).
        var endpoints = factory
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText == route)
            .ToList();

        Assert.IsNotEmpty(endpoints, route);
        foreach (var endpoint in endpoints)
        {
            Assert.AreEqual(
                policy,
                endpoint
                    .Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()
                    ?.PolicyName,
                route
            );
        }
    }

    [TestMethod]
    public async Task OneCallersFloodWaitsForItsOwnTurn()
    {
        var factory = Factory();
        var flooder = await ApiClients.SetUpAsync(factory, Token);
        _disposables.Add(flooder);
        await CreateUserAsync(
            flooder,
            new UserInput(
                "bob",
                Password: "bob-password",
                GroupIds: [(await GroupAsync(flooder, BuiltInGroup.Users)).Id]
            )
        );
        // Another account, from the same address: limits follow the account.
        var other = await ApiClients.SignInAsync(factory, "bob", "bob-password", Token);
        _disposables.Add(other);

        // As many searches as the limit allows a minute, then one more: the flood is refused, others are not.
        await Task.WhenAll(
            Enumerable
                .Range(0, RequestLimits.SearchesPerMinute)
                .Select(async _ => (await flooder.GetAsync($"{V1}/search?q=x", Token)).Dispose())
        );
        using var refused = await flooder.GetAsync($"{V1}/search?q=x", Token);
        using var served = await other.GetAsync($"{V1}/search?q=x", Token);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.AreNotEqual(HttpStatusCode.TooManyRequests, served.StatusCode);
    }

    [TestMethod]
    public async Task TheApiDocumentationNeedsItsRight()
    {
        var factory = Factory();
        await ApiClients.SetUpAsync(factory, Token);
        var visitor = Client(factory);

        // Swagger UI's pages are outside the API's versions (ApiRoutes.Docs).
        using var page = await visitor.GetAsync("/api/docs/index.html", Token);
        using var document = await visitor.GetAsync("/openapi/v1.json", Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, page.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, document.StatusCode);
    }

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
