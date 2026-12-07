namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>The events a webhook may tell (agents/docs/features/webhooks.md), as stored and sent.</summary>
public static class WebhookEvents
{
    /// <summary>Files entered the space's index: found by a scan, or uploaded, copied, extracted or restored.</summary>
    public const string FilesAdded = "files.added";

    /// <summary>A scan of the space ended, whatever its outcome.</summary>
    public const string ScanEnded = "scan.ended";

    /// <summary>A sync of the index of a connection's files ended, whatever its outcome.</summary>
    public const string SyncEnded = "sync.ended";

    /// <summary>A background task of the space failed.</summary>
    public const string TaskFailed = "task.failed";

    /// <summary>The message of the "Send test" button: never chosen, sent to that webhook only.</summary>
    public const string Test = "webhook.test";

    /// <summary>The events a webhook may be made for, in the order the page lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [FilesAdded, ScanEnded, SyncEnded, TaskFailed];

    /// <summary>The events stored for a webhook.</summary>
    public static IReadOnlyList<string> Parse(string stored) =>
        stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// The events chosen, as stored (known ones, each once, in <see cref="All"/>'s order); null when one is unknown or
    /// none is chosen.
    /// </summary>
    public static string? Normalize(IEnumerable<string>? chosen)
    {
        var list = chosen?.Select(e => e.Trim()).ToList() ?? [];
        if (list.Count == 0 || list.Any(e => !All.Contains(e, StringComparer.Ordinal)))
            return null;
        return string.Join(',', All.Where(list.Contains));
    }
}
