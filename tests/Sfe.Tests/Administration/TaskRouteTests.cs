using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Trickplay;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Administration;

/// <summary>Background tasks, their runs and schedules, and trickplay while it is off, through HTTP.</summary>
[TestClass]
public sealed class TaskRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        // Signed in as the server administrator the setup creates: every right.
        _client = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task TrickplayIsOffUntilEnabled()
    {
        var status = await GetAsync<TrickplayStatus>($"{V1}/trickplay");
        using var check = await _client.PostAsync($"{V1}/trickplay", null, Token);

        Assert.AreEqual(TrickplayState.Disabled, status.State);
        Assert.AreEqual(HttpStatusCode.Conflict, check.StatusCode);
    }

    [TestMethod]
    public async Task TrickplayActivityAndStatesAnswerWhileOff()
    {
        var activity = await GetAsync<TrickplayActivity>($"{V1}/trickplay/activity?limit=10");
        using var states = await _client.PostAsJsonAsync(
            $"{V1}/trickplay/states",
            new TrickplayStatesRequest(["Media/Holiday 2020.mp4"]),
            Json,
            Token
        );
        var body = await states.Content.ReadFromJsonAsync<TrickplayStates>(Json, Token);
        using var tooMany = await _client.PostAsJsonAsync(
            $"{V1}/trickplay/states",
            new TrickplayStatesRequest([.. Enumerable.Repeat("a.mp4", TrickplayService.MaxStatePaths + 1)]),
            Json,
            Token
        );

        Assert.AreEqual(TrickplayState.Disabled, activity.Status.State);
        Assert.IsEmpty(activity.Running);
        Assert.IsEmpty(activity.Pending);
        Assert.IsEmpty(activity.Recent);
        Assert.AreEqual(HttpStatusCode.OK, states.StatusCode);
        Assert.IsFalse(body!.Running);
        Assert.IsEmpty(body.Files);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [TestMethod]
    public async Task TasksCanBeStartedAndAreRecorded()
    {
        var overview = await GetAsync<TaskOverview>($"{V1}/tasks");
        Assert.HasCount(Enum.GetValues<BackgroundTaskKind>().Count(BackgroundTasks.IsListed), overview.Tasks);
        Assert.AreEqual(30, overview.LogRetentionDays);
        Assert.IsFalse(overview.Tasks.Single(t => t.Task == BackgroundTaskKind.Thumbnails).CanSchedule);

        using (var cancel = await _client.PostAsync($"{V1}/tasks/scan/cancel", null, Token))
            Assert.AreEqual(HttpStatusCode.Conflict, cancel.StatusCode);
        using (var unknown = await _client.PostAsync($"{V1}/tasks/1/start", null, Token))
            Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);

        using (var start = await _client.PostAsync($"{V1}/tasks/scan/start?path=Media", null, Token))
        {
            Assert.AreEqual(HttpStatusCode.Accepted, start.StatusCode);
        }

        Assert.AreEqual(ScanState.Completed, (await WaitForScanAsync()).State);

        var run = await WaitForScanRunAsync();
        Assert.AreEqual(TaskOutcome.Completed, run.Outcome);
        Assert.AreEqual("Media", run.Path);
        var details = await GetAsync<TaskRunDetails>($"{V1}/tasks/runs/{run.Id}");
        Assert.IsNotEmpty(details.Log);

        var last = (await GetAsync<TaskOverview>($"{V1}/tasks"))
            .Tasks.Single(t => t.Task == BackgroundTaskKind.Scan)
            .LastRun;
        Assert.AreEqual(run.Id, last?.Id);

        using (var clear = await _client.DeleteAsync($"{V1}/tasks/runs", Token))
            Assert.AreEqual(HttpStatusCode.NoContent, clear.StatusCode);
        Assert.IsEmpty((await GetAsync<TaskRunPage>($"{V1}/tasks/runs")).Runs);
    }

    [TestMethod]
    public async Task SchedulesCanBeCreatedChangedAndDeleted()
    {
        var start = DateTimeOffset.UtcNow.AddDays(1);
        var input = new TaskScheduleInput(
            BackgroundTaskKind.Scan,
            "Media",
            ScheduleKind.Weekly,
            start,
            0,
            ScheduleCalculator.AllDays,
            true
        );

        using var preview = await _client.PostAsJsonAsync($"{V1}/tasks/schedules/preview", input, Json, Token);
        var runs = (await preview.Content.ReadFromJsonAsync<SchedulePreview>(Json, Token))!.Runs;
        Assert.HasCount(TaskScheduleService.PreviewCount, runs);
        // A day apart on the server's clock (23 or 25 hours across a change to or from summer time).
        Assert.AreEqual(
            TimeSpan.FromDays(1),
            TimeZoneInfo.ConvertTime(runs[1], TimeZoneInfo.Local).DateTime
                - TimeZoneInfo.ConvertTime(runs[0], TimeZoneInfo.Local).DateTime
        );

        using var created = await _client.PostAsJsonAsync($"{V1}/tasks/schedules", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        var schedule = (await created.Content.ReadFromJsonAsync<TaskScheduleView>(Json, Token))!;
        Assert.AreEqual(runs[0], schedule.NextRun);

        using (
            var invalid = await _client.PutAsJsonAsync(
                $"{V1}/tasks/schedules/{schedule.Id}",
                input with
                {
                    Days = 0,
                },
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using (
            var off = await _client.PutAsJsonAsync(
                $"{V1}/tasks/schedules/{schedule.Id}",
                input with
                {
                    Enabled = false,
                },
                Json,
                Token
            )
        )
        {
            Assert.IsNull((await off.Content.ReadFromJsonAsync<TaskScheduleView>(Json, Token))!.NextRun);
        }

        Assert.AreEqual(schedule.Id, (await GetAsync<TaskOverview>($"{V1}/tasks")).Schedules.Single().Id);
        using (var deleted = await _client.DeleteAsync($"{V1}/tasks/schedules/{schedule.Id}", Token))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        Assert.IsEmpty((await GetAsync<TaskOverview>($"{V1}/tasks")).Schedules);
    }

    /// <summary>The scan's status once it stopped running; a busy machine gets <see cref="SlowWork.Limit"/>.</summary>
    private async Task<ScanStatus> WaitForScanAsync()
    {
        var deadline = DateTime.UtcNow + SlowWork.Limit(60);
        while (true)
        {
            var status = await GetAsync<ScanStatus>($"{V1}/scan");
            if (status.State != ScanState.Running)
                return status;
            Assert.IsLessThan(deadline, DateTime.UtcNow, "Scan did not finish in time.");
            await Task.Delay(50, Token);
        }
    }

    /// <summary>
    /// The scan's only run once its row is finished: the scan's state changes before the run's end is written into
    /// the history, so a busy machine can list it as still running for a moment.
    /// </summary>
    private async Task<TaskRunSummary> WaitForScanRunAsync()
    {
        var deadline = DateTime.UtcNow + SlowWork.Limit(60);
        while (true)
        {
            var run = (await GetAsync<TaskRunPage>($"{V1}/tasks/runs?task=scan")).Runs.Single();
            if (run.Finished is not null)
                return run;
            Assert.IsLessThan(deadline, DateTime.UtcNow, "The scan's run was not recorded as finished in time.");
            await Task.Delay(50, Token);
        }
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
