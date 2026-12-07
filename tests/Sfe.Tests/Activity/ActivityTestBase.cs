using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Activity;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Activity;

/// <summary>
/// What the tests of the activity share: a library, its server, an account of the Users group, the activity written
/// at once (the writer's own loop waits a second) and read as a reader sees it.
/// </summary>
public abstract class ActivityTestBase
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    protected const string Url = $"{V1}/activity";

    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => Library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        Library.Dispose();
    }

    protected WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(Library, configure);
        _disposables.Add(factory);
        return factory;
    }

    protected async Task<HttpClient> AccountAsync(WebApplicationFactory<Program> factory, HttpClient admin, string name)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        var input = new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id]);
        using (var created = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token))
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        var client = await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    protected async Task RuleAsync(HttpClient admin, string folder, FolderLevel level)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Id;
        var rule = new FolderRuleChange(folder, users, null, level);
        using var ruled = await admin.PutAsJsonAsync($"{V1}/access/folder-rules", rule, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, ruled.StatusCode, await ruled.Content.ReadAsStringAsync(Token));
    }

    /// <summary>The default library's services.</summary>
    protected async Task<IServiceProvider> LibraryAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var host = await factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token);
        return host!.Services;
    }

    /// <summary>What waits to be written, written now.</summary>
    protected async Task FlushAsync(WebApplicationFactory<Program> factory) =>
        await (await LibraryAsync(factory)).GetRequiredService<ActivityWriter>().WriteAsync(Token);

    /// <summary>
    /// The activity <paramref name="client"/> reads at <paramref name="query"/>, once it holds what
    /// <paramref name="ready"/> waits for (a job records its items as it ends, after its last answer).
    /// </summary>
    protected async Task<ActivityList> ReadAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client,
        string query = "",
        Func<ActivityList, bool>? ready = null
    )
    {
        var until = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            await FlushAsync(factory);
            var list = await GetAsync<ActivityList>(client, $"{Url}{query}");
            if (ready is null || ready(list) || DateTime.UtcNow > until)
                return list;
            await Task.Delay(100, Token);
        }
    }

    protected async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }

    protected async Task PostOkAsync(HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Json, Token);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync(Token)}");
    }
}
