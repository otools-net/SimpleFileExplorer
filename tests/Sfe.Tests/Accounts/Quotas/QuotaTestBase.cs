using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Quotas;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Accounts.Quotas;

/// <summary>
/// What the storage limits' tests share: a server that counts home folders soon after a change, an administrator,
/// the Users group giving every account <c>Homes/{user}</c>, and alice in it with her home folder made.
/// </summary>
public abstract class QuotaTestBase
{
    protected const string Quotas = $"{V1}/access/quotas";

    /// <summary>Counted 100 ms after the last change, a second at most.</summary>
    protected static readonly QuotaTimings Quick = new(
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromMinutes(1)
    );

    private readonly List<IAsyncDisposable> _factories = [];
    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    protected WebApplicationFactory<Program> Server { get; private set; } = null!;

    protected HttpClient Admin { get; private set; } = null!;

    protected HttpClient Alice { get; private set; } = null!;

    protected int AliceId { get; private set; }

    protected GroupInfo Users { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        Library = new TestLibrary();
        Directory.CreateDirectory(Library.FullPath("Homes/alice"));
        Server = Factory();
        Admin = Keep(await ApiClients.SetUpAsync(Server, Token));
        Users = await GroupAsync(Admin, BuiltInGroup.Users, Token);
        using (
            var changed = await Admin.PutAsJsonAsync(
                $"{V1}/access/groups/{Users.Id}",
                new GroupInput(
                    Users.Name,
                    Users.ExternalName,
                    [.. Users.Rights, Rights.UploadFiles, Rights.DeleteFiles],
                    Users.MemberIds,
                    "Homes/{user}"
                ),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode);
        }
        AliceId = (await CreateUserAsync(Admin, "alice", [Users.Id], Token)).Id;
        Alice = Keep(await ApiClients.SignInAsync(Server, "alice", "alice-password", Token));
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        foreach (var factory in Enumerable.Reverse(_factories))
            await factory.DisposeAsync();
        Library.Dispose();
    }

    /// <summary>A server on the library that counts home folders soon after a change.</summary>
    protected WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var basic = ApiClients.CreateFactory(Library, configure);
        var factory = basic.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<QuotaTimings>();
                services.AddSingleton(Quick);
            })
        );
        _factories.Add(factory);
        _factories.Add(basic);
        return factory;
    }

    /// <summary>The space's accounts with their storage.</summary>
    protected Task<QuotaList> ListAsync() => GetAsync<QuotaList>(Admin, Quotas, Token);

    /// <summary>Alice's storage as administrators see it.</summary>
    protected async Task<QuotaView> AliceAsync() => (await ListAsync()).Accounts.Single(a => a.UserId == AliceId);

    /// <summary>Waits until alice's home folder is counted at <paramref name="bytes"/> (10 s at most).</summary>
    protected async Task<QuotaView> UsedAsync(long bytes)
    {
        var deadline = DateTime.UtcNow + SlowWork.Limit(10);
        while (true)
        {
            var alice = await AliceAsync();
            if (alice.UsedBytes == bytes)
                return alice;
            if (DateTime.UtcNow > deadline)
                Assert.Fail($"Alice's home folder holds {alice.UsedBytes} bytes, not {bytes}.");
            await Task.Delay(50, Token);
        }
    }

    /// <summary>Sets alice's own limit (megabytes; null follows the default, 0 is none).</summary>
    protected async Task<QuotaView> LimitAliceAsync(long? megabytes)
    {
        using var response = await Admin.PutAsJsonAsync(
            $"{Quotas}/{AliceId}",
            new QuotaLimitInput(megabytes),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<QuotaView>(Json, Token))!;
    }

    /// <summary>Starts an upload of <paramref name="size"/> bytes; the answer as it came.</summary>
    protected Task<HttpResponseMessage> StartAsync(HttpClient client, string target, string name, long size) =>
        client.PostAsJsonAsync($"{V1}/files/uploads", new UploadStart(target, name, size), Json, Token);

    /// <summary>Sends <paramref name="bytes"/> at <paramref name="offset"/>; the answer as it came.</summary>
    protected Task<HttpResponseMessage> ChunkAsync(HttpClient client, string id, long offset, byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return client.PutAsync($"{V1}/files/uploads/{id}?offset={offset}", content, Token);
    }

    /// <summary>Uploads a file of <paramref name="size"/> bytes in one chunk, and finishes it.</summary>
    protected async Task UploadAsync(HttpClient client, string target, string name, int size)
    {
        using var started = await StartAsync(client, target, name, size);
        Assert.AreEqual(HttpStatusCode.Created, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        var upload = (await started.Content.ReadFromJsonAsync<UploadInfo>(Json, Token))!;
        using (var chunk = await ChunkAsync(client, upload.Id, 0, new byte[size]))
            Assert.AreEqual(HttpStatusCode.OK, chunk.StatusCode, await chunk.Content.ReadAsStringAsync(Token));
        using var finished = await client.PostAsJsonAsync(
            $"{V1}/files/uploads/{upload.Id}/finish",
            new UploadFinish(),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, finished.StatusCode, await finished.Content.ReadAsStringAsync(Token));
    }

    /// <summary>Sends <paramref name="paths"/> to the trash.</summary>
    protected async Task DeleteAsync(HttpClient client, params string[] paths)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/files/delete", new DeleteRequest(paths), Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>Runs a move or copy to its end: its last view.</summary>
    protected async Task<FileJobView> JobAsync(HttpClient client, FileJobRequest request)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/files/jobs", request, Json, Token);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        var job = (await response.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!;
        var deadline = DateTime.UtcNow + SlowWork.Limit(30);
        while (job.State is not (FileJobState.Completed or FileJobState.Cancelled))
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail($"Job {job.Id} is {job.State}.");
            await Task.Delay(20, Token);
            job = await GetAsync<FileJobView>(client, $"{V1}/files/jobs/{job.Id}", Token);
        }
        return job;
    }

    /// <summary>Scans the whole library to its end.</summary>
    protected async Task ScanAsync()
    {
        using (var started = await Admin.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Json, Token))
            Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode);
        var deadline = DateTime.UtcNow + SlowWork.Limit(30);
        while ((await GetAsync<ScanStatus>(Admin, $"{V1}/scan", Token)).State == ScanState.Running)
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail("The scan did not finish in time.");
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
