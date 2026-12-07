using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Webhooks;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// The events: a scan tells its new files in one message and its end in another; files added one after the other are
/// gathered into one message per burst, never one per file; a failed run tells <c>task.failed</c>.
/// </summary>
[TestClass]
public sealed class WebhookEventTests : WebhookTestBase
{
    [TestMethod]
    public async Task AScanTellsItsNewFilesOnceAndItsEnd()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);
        var created = await CreateAsync(admin);

        using (var scan = await admin.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Json, Token))
            scan.EnsureSuccessStatusCode();
        await UntilAsync(() => Task.FromResult(Types().Contains(WebhookEvents.ScanEnded)), "the scan's end");
        await UntilAsync(() => Task.FromResult(Types().Contains(WebhookEvents.FilesAdded)), "the files added");

        var files = Receiver.Requests.Where(r => TypeOf(r) == WebhookEvents.FilesAdded).ToList();
        using var added = JsonDocument.Parse(files.Single().Body);
        var data = added.RootElement.GetProperty("data");
        using var ended = JsonDocument.Parse(Receiver.Requests.First(r => TypeOf(r) == WebhookEvents.ScanEnded).Body);
        var fileCount = Directory.GetFiles(Library.Root, "*", SearchOption.AllDirectories).Length;
        Assert.AreEqual(fileCount, data.GetProperty("count").GetInt32());
        Assert.IsTrue(data.GetProperty("paths").GetArrayLength() is > 0 and <= NewFiles.MaxSamples);
        Assert.AreEqual("completed", ended.RootElement.GetProperty("data").GetProperty("outcome").GetString());
        Assert.IsTrue(Receiver.Requests.All(r => WebhookReceiver.Verify(r, created.Secret)));
    }

    [TestMethod]
    public async Task FilesAddedOneAfterTheOtherMakeOneMessagePerBurst()
    {
        var factory = Factory(worker: false);
        var admin = await AdminAsync(factory);
        var hook = (await CreateAsync(admin, events: WebhookEvents.FilesAdded)).Webhook;
        var tenant = await TenantAsync(hook.Id);
        var clock = new SettableTime(DateTimeOffset.UtcNow);
        var outbox = ActivatorUtilities.CreateInstance<WebhookOutbox>(factory.Services, clock);
        var triggers = new WebhookTriggers(outbox, Quick, clock, NullLogger<WebhookTriggers>.Instance);

        for (var i = 0; i < 30; i++)
        {
            triggers.FilesAdded(tenant, 1, [new WebhookPath($"Media/upload-{i}.jpg")]);
            clock.Advance(TimeSpan.FromMilliseconds(100));
            await triggers.WriteAsync(Token);
        }
        var during = await CountAsync();
        clock.Advance(Quick.Quiet);
        await triggers.WriteAsync(Token);
        triggers.FilesAdded(tenant, 2, [new WebhookPath("Media/later.jpg")]);
        clock.Advance(Quick.Quiet);
        await triggers.WriteAsync(Token);

        await using var db = Library.AccessContext();
        var bodies = await db.WebhookDeliveries.OrderBy(d => d.Id).Select(d => d.Body).ToListAsync(Token);
        Assert.AreEqual(0, during, "Nothing while files keep coming");
        Assert.HasCount(2, bodies);
        using var first = JsonDocument.Parse(bodies[0]);
        var data = first.RootElement.GetProperty("data");
        Assert.AreEqual(30, data.GetProperty("count").GetInt32());
        Assert.AreEqual(NewFiles.MaxSamples, data.GetProperty("paths").GetArrayLength());
    }

    [TestMethod]
    public async Task ABurstThatNeverStopsIsToldAfterTheLongestWait()
    {
        var factory = Factory(worker: false);
        var admin = await AdminAsync(factory);
        var hook = (await CreateAsync(admin, events: WebhookEvents.FilesAdded)).Webhook;
        var tenant = await TenantAsync(hook.Id);
        var clock = new SettableTime(DateTimeOffset.UtcNow);
        var outbox = ActivatorUtilities.CreateInstance<WebhookOutbox>(factory.Services, clock);
        var triggers = new WebhookTriggers(outbox, Quick, clock, NullLogger<WebhookTriggers>.Instance);

        var elapsed = TimeSpan.Zero;
        while (await CountAsync() == 0 && elapsed < TimeSpan.FromMinutes(1))
        {
            triggers.FilesAdded(tenant, 1, []);
            clock.Advance(TimeSpan.FromMilliseconds(100));
            elapsed += TimeSpan.FromMilliseconds(100);
            await triggers.WriteAsync(Token);
        }

        Assert.IsTrue(elapsed >= Quick.MaxWait && elapsed < Quick.MaxWait + TimeSpan.FromSeconds(1), $"{elapsed}");
    }

    [TestMethod]
    public async Task AFailedRunTellsTaskFailedAndTransfersAreNotTold()
    {
        var factory = Factory(worker: false);
        var admin = await AdminAsync(factory);
        var hook = (await CreateAsync(admin, events: [WebhookEvents.TaskFailed, WebhookEvents.SyncEnded])).Webhook;
        var tenant = await TenantAsync(hook.Id);
        var triggers = factory.Services.GetRequiredService<WebhookTriggers>();
        var now = DateTimeOffset.Now;
        var failed = new TaskRunSummary(
            1,
            BackgroundTaskKind.PhotoDetails,
            null,
            TaskTrigger.Manual,
            null,
            now,
            now,
            TaskOutcome.Failed,
            "x"
        );
        var transfer = failed with { Task = BackgroundTaskKind.Transfer };
        var sync = failed with { Task = BackgroundTaskKind.ConnectionIndex, Outcome = TaskOutcome.Completed };

        triggers.TaskEnded(tenant, failed, null);
        triggers.TaskEnded(tenant, transfer, null);
        triggers.TaskEnded(tenant, sync, null);
        await triggers.WriteAsync(Token);

        await using var db = Library.AccessContext();
        var events = await db.WebhookDeliveries.OrderBy(d => d.Id).Select(d => d.Event).ToListAsync(Token);
        CollectionAssert.AreEqual(new[] { WebhookEvents.TaskFailed, WebhookEvents.SyncEnded }, events);
    }

    private List<string> Types() => Receiver.Requests.Select(TypeOf).ToList();

    private static string TypeOf(WebhookReceiver.Received request)
    {
        using var body = JsonDocument.Parse(request.Body);
        return body.RootElement.GetProperty("type").GetString()!;
    }

    private async Task<int> TenantAsync(int webhookId)
    {
        await using var db = Library.AccessContext();
        return await db.Webhooks.Where(w => w.Id == webhookId).Select(w => w.TenantId).SingleAsync(Token);
    }

    private async Task<int> CountAsync()
    {
        await using var db = Library.AccessContext();
        return await db.WebhookDeliveries.CountAsync(Token);
    }
}
