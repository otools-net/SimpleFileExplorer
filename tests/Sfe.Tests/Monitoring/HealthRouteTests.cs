using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Monitoring;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Monitoring;

/// <summary>
/// The probes of Docker and Kubernetes (<see cref="HealthEndpoints"/>): they answer anyone with one word, before the
/// setup, during an update and in Local mode; readiness follows the accounts database. Runs on SQLite and PostgreSQL
/// (but the unreadable database, made from a file).
/// </summary>
[TestClass]
public sealed class HealthRouteTests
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
    public async Task BothAnswerStrangersWithOneWordBeforeAndAfterTheSetup()
    {
        var factory = Factory();
        var visitor = Keep(ApiClients.Create(factory));

        await AssertAnswerAsync(visitor, HealthEndpoints.Live, HttpStatusCode.OK, "Healthy");
        await AssertAnswerAsync(visitor, HealthEndpoints.Ready, HttpStatusCode.OK, "Healthy");
        Keep(await ApiClients.SetUpAsync(factory, Token));
        await AssertAnswerAsync(visitor, HealthEndpoints.Live, HttpStatusCode.OK, "Healthy");
        await AssertAnswerAsync(visitor, HealthEndpoints.Ready, HttpStatusCode.OK, "Healthy");

        using var head = await visitor.SendAsync(new HttpRequestMessage(HttpMethod.Head, HealthEndpoints.Ready), Token);
        using var post = await visitor.PostAsync(HealthEndpoints.Live, null, Token);
        using var page = await visitor.GetAsync("/health", Token);
        Assert.AreEqual(HttpStatusCode.OK, head.StatusCode);
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        Assert.AreNotEqual("Healthy", await page.Content.ReadAsStringAsync(Token), "/health stays the client's page");
    }

    [TestMethod]
    public async Task AnInstallWaitingForItsUpdateIsDegradedButStillServed()
    {
        await using (var first = ApiClients.CreateFactory(_library))
        {
            (await ApiClients.SetUpAsync(first, Token)).Dispose();
            await using var db = await first
                .Services.GetRequiredService<IDbContextFactory<AccessDbContext>>()
                .CreateDbContextAsync(Token);
            await db
                .ServerProperties.Where(p => p.Key == ServerProperty.VersionKey)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Value, "1.99.0"), Token);
        }

        var visitor = Keep(ApiClients.Create(Factory()));

        await AssertAnswerAsync(visitor, HealthEndpoints.Live, HttpStatusCode.OK, "Healthy");
        await AssertAnswerAsync(visitor, HealthEndpoints.Ready, HttpStatusCode.OK, "Degraded");
    }

    [TestMethod]
    public async Task AServerWhoseDatabaseCannotBeReadIsAliveButNotReady()
    {
        TestLibrary.RequireSqlite();
        await File.WriteAllTextAsync(_library.DatabasePath, "not a database", Token);
        var visitor = Keep(ApiClients.Create(Factory()));

        await AssertAnswerAsync(visitor, HealthEndpoints.Live, HttpStatusCode.OK, "Healthy");
        await AssertAnswerAsync(visitor, HealthEndpoints.Ready, HttpStatusCode.ServiceUnavailable, "Unhealthy");
    }

    [TestMethod]
    public async Task ALocalServerAnswersTheProbesOfOtherComputers()
    {
        var factory = Factory(settings => settings["Sfe:Mode"] = "Local");
        Keep(await ApiClients.SetUpAsync(factory, Token));
        var other = Keep(ApiClients.CreateFrom(factory, "192.168.1.20"));

        await AssertAnswerAsync(other, HealthEndpoints.Ready, HttpStatusCode.OK, "Healthy");
    }

    private async Task AssertAnswerAsync(HttpClient client, string path, HttpStatusCode status, string body)
    {
        using var response = await client.GetAsync(path, Token);

        Assert.AreEqual(status, response.StatusCode, path);
        Assert.AreEqual(body, await response.Content.ReadAsStringAsync(Token), path);
        Assert.IsTrue(response.Headers.CacheControl?.NoStore ?? false, "Never kept by a proxy");
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null) =>
        Keep(ApiClients.CreateFactory(_library, configure));

    private T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }
}
