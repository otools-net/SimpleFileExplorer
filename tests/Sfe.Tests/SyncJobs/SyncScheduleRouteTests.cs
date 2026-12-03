using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.SyncJobs;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>
/// Sync jobs started by schedules (<see cref="ScheduledSyncRuns"/>): a schedule names its job, runs it as its owner
/// into the task history, says why when it can't, and goes with the job.
/// </summary>
[TestClass]
public sealed class SyncScheduleRouteTests
{
    private readonly FakeProvider _provider = new();
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private SyncJobsApi _jobs = null!;
    private FakeAccount _account = null!;
    private int _connection;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients
            .CreateFactory(_library)
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services => services.AddSingleton<IConnectionProvider>(_provider))
            );
        _admin = await ApiClients.SetUpAsync(_factory, Cancel);
        _jobs = new SyncJobsApi(_admin, Cancel);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var adminId = (await accounts.GetServerAdminIdsAsync(Cancel)).Single();
        _account = _provider.Account("acct").WithFolder("Photos/Backup");
        var made = await _factory
            .Services.GetRequiredService<ConnectionService>()
            .CreateAsync(
                new(FakeProvider.FakeKind, "Files", ConnectionLevel.Account, OwnerId: adminId, RootPath: "Photos"),
                new ConnectionGrant("acct", "acct@fake", "id:acct"),
                adminId,
                Cancel
            );
        _connection = made.Value!.Id;
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AScheduleRunsTheJobAsItsOwner()
    {
        var job = await _jobs.CreateAsync(Job());

        var schedule = await ScheduleAsync(job.Id);
        var listed = await _jobs.EndedAsync(job.Id);
        var run = await ScheduledRunAsync();

        Assert.AreEqual("Copy", schedule.Path, "A sync job's schedule shows the job's name");
        Assert.AreEqual(job.Id, schedule.JobId);
        Assert.AreEqual((TaskOutcome.Completed, schedule.Id), (run.Outcome, run.ScheduleId), run.Summary);
        Assert.AreEqual("Copy", run.Path);
        Assert.IsTrue(_account.Exists("Photos/Backup/AFile1.txt"), "Copied with the owner's rights");
        Assert.AreEqual(1, listed.Schedules);
        var ended = await _jobs.EndedAsync(job.Id);
        Assert.IsNotNull(ended.LastRun, "The job's last run is the scheduled one");
        Assert.IsNull(ended.NextRun, "A one-off that has run");
    }

    [TestMethod]
    public async Task ARunThatCannotStartIsAFailedRunSayingWhy()
    {
        var job = await _jobs.CreateAsync(Job());
        await _factory.Services.GetRequiredService<ConnectionService>().MarkNeedsReconnectingAsync(_connection, Cancel);

        await ScheduleAsync(job.Id);
        var run = await ScheduledRunAsync();

        Assert.AreEqual(TaskOutcome.Failed, run.Outcome);
        StringAssert.StartsWith(run.Summary, "Not run. ");
        Assert.IsFalse(_account.Exists("Photos/Backup/AFile1.txt"));
    }

    [TestMethod]
    public async Task AScheduleNeedsAnExistingJobAndGoesWithIt()
    {
        var job = await _jobs.CreateAsync(Job());

        using var none = await SaveScheduleAsync(Input(null));
        using var unknown = await SaveScheduleAsync(Input(job.Id + 100));
        var schedule = await ScheduleAsync(job.Id, inMinutes: 60);
        var before = await _jobs.EndedAsync(job.Id);
        using var deleted = await _admin.DeleteAsync($"{ApiPaths.V1}/sync-jobs/{job.Id}", Cancel);
        var overview = await _admin.GetFromJsonAsync<TaskOverview>($"{ApiPaths.V1}/tasks", SyncJobsApi.Json, Cancel);

        Assert.AreEqual(HttpStatusCode.BadRequest, none.StatusCode);
        StringAssert.Contains(await none.Content.ReadAsStringAsync(Cancel), "jobId");
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.AreEqual((1, schedule.NextRun), (before.Schedules, before.NextRun));
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.IsEmpty(overview!.Schedules);
    }

    private SyncJobInput Job() => new("Copy", new SyncPlace(null, "ChildDir"), new SyncPlace(_connection, "Backup"));

    private static TaskScheduleInput Input(int? jobId, double inMinutes = 1.0 / 60) =>
        new(
            BackgroundTaskKind.Sync,
            null,
            ScheduleKind.Once,
            // Whole seconds, as a client sends: PostgreSQL keeps microseconds, not .NET's ticks.
            NextWholeSecond(DateTimeOffset.UtcNow.AddMinutes(inMinutes)),
            0,
            0,
            true,
            jobId
        );

    private Task<HttpResponseMessage> SaveScheduleAsync(TaskScheduleInput input) =>
        _admin.PostAsJsonAsync($"{ApiPaths.V1}/tasks/schedules", input, SyncJobsApi.Json, Cancel);

    /// <summary>A one-off schedule of the job, a second from now (or later).</summary>
    private async Task<TaskScheduleView> ScheduleAsync(int jobId, double inMinutes = 1.0 / 60)
    {
        using var response = await SaveScheduleAsync(Input(jobId, inMinutes));
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<TaskScheduleView>(SyncJobsApi.Json, Cancel))!;
    }

    /// <summary>The sync run a schedule started, once it ended.</summary>
    private async Task<TaskRunSummary> ScheduledRunAsync()
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var page = await _admin.GetFromJsonAsync<TaskRunPage>(
                $"{ApiPaths.V1}/tasks/runs?task=sync",
                SyncJobsApi.Json,
                Cancel
            );
            if (page!.Runs.FirstOrDefault(r => r.Trigger == TaskTrigger.Schedule) is { Finished: not null } run)
                return run;
            Assert.IsLessThan(until, DateTime.UtcNow, "No scheduled run ended");
            await Task.Delay(100, Cancel);
        }
    }

    private static DateTimeOffset NextWholeSecond(DateTimeOffset value) =>
        value.AddTicks((TimeSpan.TicksPerSecond - value.Ticks % TimeSpan.TicksPerSecond) % TimeSpan.TicksPerSecond);
}
