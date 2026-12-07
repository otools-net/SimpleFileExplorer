using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Api.Endpoints.Webhooks;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Webhooks;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// What the webhooks' tests share: a server whose calls out reach a <see cref="WebhookReceiver"/> (or the network, for
/// the address checks), with short waits, and its administrator's routes.
/// </summary>
public abstract class WebhookTestBase
{
    protected const string Hooks = $"{V1}/webhooks";

    /// <summary>Waits short enough for a test: files told after 300 ms of quiet, retries after 100 and 200 ms.</summary>
    protected static readonly WebhookTimings Quick = new(
        TimeSpan.FromMilliseconds(300),
        TimeSpan.FromSeconds(5),
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200)],
        4,
        TimeSpan.FromSeconds(5)
    );

    private readonly List<IAsyncDisposable> _factories = [];
    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    protected WebhookReceiver Receiver { get; } = new();

    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void InitializeLibrary() => Library = new TestLibrary();

    [TestCleanup]
    public async Task CleanupLibraryAsync()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        foreach (var factory in Enumerable.Reverse(_factories))
            await factory.DisposeAsync();
        Library.Dispose();
    }

    /// <summary>
    /// A server whose webhooks call <see cref="Receiver"/> (or the network with <paramref name="network"/>), with
    /// <paramref name="timings"/> (<see cref="Quick"/>), and without its worker when <paramref name="worker"/> is
    /// false (the test sends itself).
    /// </summary>
    protected WebApplicationFactory<Program> Factory(
        Action<IDictionary<string, string?>>? configure = null,
        WebhookTimings? timings = null,
        bool worker = true,
        bool network = false
    )
    {
        var basic = ApiClients.CreateFactory(Library, configure);
        var factory = basic.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<WebhookTimings>();
                services.AddSingleton(timings ?? Quick);
                if (!network)
                {
                    services.RemoveAll<OutboundPolicy>();
                    services.AddSingleton(new OutboundPolicy(() => Receiver));
                }
                if (!worker)
                {
                    var hosted = services.First(d => d.ImplementationType == typeof(WebhookWorker));
                    services.Remove(hosted);
                }
            })
        );
        _factories.Add(factory);
        _factories.Add(basic);
        return factory;
    }

    /// <summary>The server administrator's client.</summary>
    protected async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory) =>
        Keep(await ApiClients.SetUpAsync(factory, Token));

    /// <summary>A webhook made by <paramref name="client"/> for <paramref name="events"/> (all when none).</summary>
    protected async Task<WebhookCreated> CreateAsync(
        HttpClient client,
        string url = "https://hooks.example.com/sfe",
        params string[] events
    )
    {
        var input = new WebhookInput("Home", url, events.Length > 0 ? events : WebhookEvents.All, true);
        using var response = await client.PostAsJsonAsync(Hooks, input, Json, Token);
        var body = await response.Content.ReadAsStringAsync(Token);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, body);
        return (await response.Content.ReadFromJsonAsync<WebhookCreated>(Json, Token))!;
    }

    /// <summary>The answer of a POST of <paramref name="input"/> (status, body).</summary>
    protected async Task<(HttpStatusCode Status, string Body)> PostAsync(HttpClient client, WebhookInput input)
    {
        using var response = await client.PostAsJsonAsync(Hooks, input, Json, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>The webhook's last messages.</summary>
    protected Task<List<WebhookDeliveryInfo>> DeliveriesAsync(HttpClient client, int id) =>
        GetAsync<List<WebhookDeliveryInfo>>(client, $"{Hooks}/{id}/deliveries", Token);

    /// <summary>Waits until <paramref name="done"/> holds (10 s at most).</summary>
    protected async Task UntilAsync(Func<Task<bool>> done, string what)
    {
        var deadline = DateTime.UtcNow + SlowWork.Limit(10);
        while (!await done())
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail($"Waited too long for {what}.");
            await Task.Delay(50, Token);
        }
    }

    protected T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }
}
