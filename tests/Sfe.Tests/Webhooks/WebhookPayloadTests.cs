using System.Text.Json;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Webhooks;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// What a message tells, by what the webhook's account sees: paths only where it may browse (and where links really
/// lead), tasks' summaries and connections' names only with the tasks' right, nothing once the account is gone; the
/// signature as the specification computes it.
/// </summary>
[TestClass]
public sealed class WebhookPayloadTests
{
    private static readonly WebhookPath[] Samples =
    [
        new("Media/a.jpg"),
        new("Private/b.jpg"),
        new("Media/link/c.jpg", "Private/c.jpg"),
    ];

    [TestMethod]
    public void PathsAreThoseTheAccountSees()
    {
        var news = WebhookPayloads.FilesAdded(1, 3, Samples);

        var limited = Data(news, Viewer([Rights.Browse], ("Private", FolderLevel.Hidden)));
        var everywhere = Data(news, Viewer([Rights.Browse]));
        var gone = Data(news, new WebhookViewer(null));

        Assert.AreEqual(3, limited.GetProperty("count").GetInt32(), "The count is always told");
        CollectionAssert.AreEqual(new[] { "Media/a.jpg" }, Paths(limited));
        CollectionAssert.AreEqual(new[] { "Media/a.jpg", "Private/b.jpg", "Media/link/c.jpg" }, Paths(everywhere));
        Assert.IsFalse(gone.TryGetProperty("paths", out _), "No paths once the account is gone");
    }

    [TestMethod]
    public void SummariesAndConnectionsOnlyForThoseWhoSeeTheTasks()
    {
        var sync = Run(BackgroundTaskKind.ConnectionIndex, "My Dropbox", TaskOutcome.Failed, "Token expired.");
        var news = WebhookPayloads.TaskEnded(1, WebhookEvents.TaskFailed, sync, null);

        var browser = Data(news, Viewer([Rights.Browse]));
        var tasks = Data(news, Viewer([Rights.Browse, Rights.ViewTasks]));

        Assert.IsFalse(browser.TryGetProperty("summary", out _));
        Assert.IsFalse(browser.TryGetProperty("path", out _));
        Assert.AreEqual("Token expired.", tasks.GetProperty("summary").GetString());
        Assert.AreEqual("My Dropbox", tasks.GetProperty("path").GetString());
        Assert.AreEqual("failed", tasks.GetProperty("outcome").GetString());
        Assert.AreEqual("connectionIndex", tasks.GetProperty("task").GetString());
    }

    [TestMethod]
    public void AScansFolderOnlyWhereTheAccountSeesIt()
    {
        var scan = Run(BackgroundTaskKind.Scan, "Private", TaskOutcome.Completed, "3 folders scanned");
        var news = WebhookPayloads.TaskEnded(1, WebhookEvents.ScanEnded, scan, new WebhookPath("Private"));

        var hidden = Data(news, Viewer([Rights.Browse, Rights.ViewTasks], ("Private", FolderLevel.Hidden)));
        var seen = Data(news, Viewer([Rights.Browse, Rights.ViewTasks]));

        Assert.IsFalse(hidden.TryGetProperty("path", out _));
        Assert.AreEqual("Private", seen.GetProperty("path").GetString());
    }

    [TestMethod]
    public void TheBodyHasTypeTimeSpaceAndData()
    {
        var time = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(1));

        using var body = JsonDocument.Parse(WebhookPayloads.Body("files.added", time, "home", new { count = 2 }));

        var root = body.RootElement;
        Assert.AreEqual("files.added", root.GetProperty("type").GetString());
        Assert.AreEqual("2026-12-07T09:00:00+00:00", root.GetProperty("timestamp").GetString());
        Assert.AreEqual("home", root.GetProperty("space").GetString());
        Assert.AreEqual(2, root.GetProperty("data").GetProperty("count").GetInt32());
    }

    [TestMethod]
    public void TheSignatureIsTheSpecificationsHmac()
    {
        var secret = WebhookSecrets.New();
        var signature = WebhookSignature.Sign(secret, "msg_1", 1_700_000_000, "{\"a\":1}");
        var received = new Infrastructure.WebhookReceiver.Received(
            new Uri("https://hooks.example.com/"),
            new()
            {
                ["webhook-id"] = "msg_1",
                ["webhook-timestamp"] = "1700000000",
                ["webhook-signature"] = signature,
            },
            "{\"a\":1}"
        );

        Assert.IsTrue(Infrastructure.WebhookReceiver.Verify(received, secret));
        Assert.AreEqual(32, WebhookSecrets.KeyOf(secret).Length);
        Assert.AreNotEqual(secret, WebhookSecrets.New());
    }

    [TestMethod]
    public void EventsAreKeptInTheirOrderAndUnknownOnesRefused()
    {
        Assert.AreEqual(
            "files.added,task.failed",
            WebhookEvents.Normalize([WebhookEvents.TaskFailed, WebhookEvents.FilesAdded, WebhookEvents.TaskFailed])
        );
        Assert.IsNull(WebhookEvents.Normalize([]));
        Assert.IsNull(WebhookEvents.Normalize(["files.added", "files.deleted"]));
    }

    private static TaskRunSummary Run(BackgroundTaskKind task, string path, TaskOutcome outcome, string summary) =>
        new(
            7,
            task,
            path,
            TaskTrigger.Manual,
            null,
            DateTimeOffset.Now.AddMinutes(-1),
            DateTimeOffset.Now,
            outcome,
            summary
        );

    private static WebhookViewer Viewer(string[] rights, params (string Path, FolderLevel Level)[] rules)
    {
        var granted = rights.ToHashSet();
        var folders =
            rules.Length == 0
                ? null
                : FolderPolicy.Compile([
                    new FolderPrincipal(rules.ToDictionary(r => r.Path, r => r.Level), granted, true),
                ]);
        return new WebhookViewer(new EffectiveAccess(granted, false, false, true, folders));
    }

    private static JsonElement Data(WebhookNews news, WebhookViewer viewer)
    {
        var body = WebhookPayloads.Body(news.Event, DateTimeOffset.UtcNow, "home", news.Data(viewer));
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private static string[] Paths(JsonElement data) =>
        data.GetProperty("paths").EnumerateArray().Select(p => p.GetString()!).ToArray();
}
