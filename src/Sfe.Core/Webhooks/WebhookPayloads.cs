using System.Text.Json;
using System.Text.Json.Serialization;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// The JSON messages webhooks send (agents/docs/features/webhooks.md): <c>{ type, timestamp, space, data }</c>, as
/// the Standard Webhooks specification suggests. Paths, connections' names and tasks' summaries only where the
/// webhook's account sees them.
/// </summary>
public static class WebhookPayloads
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The body of a message.</summary>
    public static string Body(string type, DateTimeOffset time, string space, object data) =>
        JsonSerializer.Serialize(
            new
            {
                type,
                timestamp = time.ToUniversalTime(),
                space,
                data,
            },
            Json
        );

    /// <summary>Files entered the index: how many, and those of the first few that the viewer sees.</summary>
    public static WebhookNews FilesAdded(int tenantId, int count, IReadOnlyList<WebhookPath> samples) =>
        new(tenantId, WebhookEvents.FilesAdded, viewer =>
        {
            var seen = samples.Where(viewer.Sees).Select(p => p.Relative).ToList();
            return new { count, paths = seen.Count > 0 ? seen : null };
        });

    /// <summary>A run of a task ended (<see cref="WebhookEvents.ScanEnded"/>, <see cref="WebhookEvents.SyncEnded"/>,
    /// <see cref="WebhookEvents.TaskFailed"/>): its path only for a scan the viewer sees, its summary and a
    /// connection's name only for a viewer of the tasks.</summary>
    public static WebhookNews TaskEnded(int tenantId, string type, TaskRunSummary run, WebhookPath? scanned) =>
        new(tenantId, type, viewer => new
        {
            runId = run.Id > 0 ? run.Id : (long?)null,
            task = run.Task,
            outcome = run.Outcome,
            path = PathOf(run, scanned, viewer),
            started = run.Started.ToUniversalTime(),
            finished = run.Finished?.ToUniversalTime(),
            summary = viewer.SeesTasks ? run.Summary : null,
        });

    /// <summary>The message of the "Send test" button.</summary>
    public static object Test() => new { message = "This is a test message from SFE." };

    private static string? PathOf(TaskRunSummary run, WebhookPath? scanned, WebhookViewer viewer) =>
        run.Task switch
        {
            BackgroundTaskKind.Scan => scanned is not null && viewer.Sees(scanned) ? scanned.Relative : null,
            BackgroundTaskKind.ConnectionIndex => viewer.SeesTasks ? run.Path : null,
            _ => null,
        };
}
