using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// Takes what is done in the space for its activity (agents/docs/features/activity.md), one call per operation, from
/// the flow that did it: it only queues (never waits, never touches the database), so file operations are not slowed;
/// <see cref="ActivityWriter"/> groups and writes from its own loop. Nothing is taken while the space's activity is
/// off.
/// </summary>
public sealed class ActivityRecorder(
    IOptionsMonitor<SfeOptions> options,
    TimeProvider clock,
    ILogger<ActivityRecorder> logger
)
{
    /// <summary>The most operations waiting to be written; more are dropped (and said once in the log).</summary>
    public const int MaxQueued = 10_000;

    private readonly Channel<ActivityNews> _news = Channel.CreateBounded<ActivityNews>(
        new BoundedChannelOptions(MaxQueued) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true }
    );
    private int _dropped;

    /// <summary>What waits to be written.</summary>
    internal ChannelReader<ActivityNews> Queued => _news.Reader;

    /// <summary>The space keeps its activity.</summary>
    public bool IsOn => options.CurrentValue.Files.Activity.Enabled;

    /// <summary>
    /// Items of an operation (<paramref name="kind"/>, by <paramref name="actor"/>, null for a scan), taken by folder:
    /// one line per folder they are in and folder they came from, files apart from folders.
    /// </summary>
    public void Items(ActivityKind kind, FileActor? actor, IEnumerable<ActivityItem> items, string? detail = null)
    {
        if (!IsOn)
            return;
        var groups = items
            .Where(i => Path.GetDirectoryName(i.Full) is not null)
            .GroupBy(i => (Folder: Path.GetDirectoryName(i.Full)!, From: ParentOf(i.From), i.IsFolder));
        foreach (var group in groups)
        {
            var list = group.Select(i => Path.GetFileName(i.Full)).ToList();
            Record(
                new ActivityNews(kind, actor, group.Key.Folder, group.Key.IsFolder, list.Count, Names(list))
                {
                    From = group.Key.From,
                    Detail = detail,
                }
            );
        }
    }

    /// <summary>One item of an operation, as <see cref="Items"/>.</summary>
    public void Item(ActivityKind kind, FileActor? actor, ActivityItem item, string? detail = null) =>
        Items(kind, actor, [item], detail);

    /// <summary>
    /// Files a scan found in one folder: <paramref name="count"/> of them, the first few named.
    /// </summary>
    public void Found(string folder, int count, IReadOnlyList<string> names) =>
        Record(new ActivityNews(ActivityKind.Added, null, folder, false, count, Names(names)));

    private void Record(ActivityNews news)
    {
        if (!IsOn || news.Count <= 0)
            return;
        if (_news.Writer.TryWrite(news with { At = Now() }))
            return;
        if (Interlocked.Increment(ref _dropped) == 1)
            logger.LogWarning("The activity is written too slowly: operations are left out of it");
    }

    /// <summary>Now, in whole milliseconds (PostgreSQL keeps microseconds, the others more or fewer).</summary>
    private DateTime Now()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);
    }

    private static string? ParentOf(string? full) => full is null ? null : Path.GetDirectoryName(full);

    private static IReadOnlyList<string> Names(IEnumerable<string> names) =>
        [.. names.Where(n => n.Length > 0).Take(ActivityEntry.MaxNames)];
}
