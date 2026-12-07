using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// What the spaces tell their webhooks (agents/docs/features/webhooks.md), taken without waiting from the flow that
/// raised it and written by <see cref="RunAsync"/> (the Api's worker): runs of tasks that ended, and files added,
/// gathered per space into one message per burst (none came for <see cref="WebhookTimings.Quiet"/>, or the first
/// waited <see cref="WebhookTimings.MaxWait"/>): never one call per file.
/// </summary>
public sealed class WebhookTriggers(
    WebhookOutbox outbox,
    WebhookTimings timings,
    TimeProvider clock,
    ILogger<WebhookTriggers> logger
)
{
    private readonly Channel<WebhookNews> _news = Channel.CreateBounded<WebhookNews>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true }
    );
    private readonly Dictionary<int, FileBurst> _bursts = [];
    private readonly Lock _gate = new();

    private sealed class FileBurst(DateTimeOffset first)
    {
        public DateTimeOffset First { get; } = first;
        public DateTimeOffset Last { get; set; } = first;
        public int Count { get; set; }
        public List<WebhookPath> Samples { get; } = [];
    }

    /// <summary>
    /// A run of the space's tasks ended: a scan tells <see cref="WebhookEvents.ScanEnded"/>, a sync of connections
    /// <see cref="WebhookEvents.SyncEnded"/>, any failed run <see cref="WebhookEvents.TaskFailed"/> too. Transfers
    /// are not told (their jobs are).
    /// </summary>
    /// <param name="tenantId">The space.</param>
    /// <param name="run">The run as it ended.</param>
    /// <param name="scanned">The folder of a scan, for the webhooks whose account sees it.</param>
    public void TaskEnded(int tenantId, TaskRunSummary run, WebhookPath? scanned)
    {
        if (run.Task == BackgroundTaskKind.Transfer)
            return;
        if (run.Task == BackgroundTaskKind.Scan)
            _news.Writer.TryWrite(WebhookPayloads.TaskEnded(tenantId, WebhookEvents.ScanEnded, run, scanned));
        if (run.Task == BackgroundTaskKind.ConnectionIndex)
            _news.Writer.TryWrite(WebhookPayloads.TaskEnded(tenantId, WebhookEvents.SyncEnded, run, scanned));
        if (run.Outcome == TaskOutcome.Failed)
            _news.Writer.TryWrite(WebhookPayloads.TaskEnded(tenantId, WebhookEvents.TaskFailed, run, scanned));
    }

    /// <summary>Files entered the space's index: added to the space's burst.</summary>
    public void FilesAdded(int tenantId, int count, IReadOnlyList<WebhookPath> samples)
    {
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            if (!_bursts.TryGetValue(tenantId, out var burst))
                _bursts[tenantId] = burst = new FileBurst(now);
            burst.Last = now;
            burst.Count += count;
            burst.Samples.AddRange(samples.Take(NewFiles.MaxSamples - burst.Samples.Count));
        }
    }

    /// <summary>Writes what came until <paramref name="stoppingToken"/>.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var tick = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            tick.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                await _news.Reader.WaitToReadAsync(tick.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
            catch (OperationCanceledException)
            {
                return;
            }
            await TryWriteAsync(stoppingToken);
        }
    }

    /// <summary>Writes the news waiting and the bursts of files whose time has come.</summary>
    public async Task WriteAsync(CancellationToken cancellationToken)
    {
        while (_news.Reader.TryRead(out var news))
            await outbox.QueueAsync(news, cancellationToken);
        foreach (var news in DueBursts())
            await outbox.QueueAsync(news, cancellationToken);
    }

    private async Task TryWriteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WriteAsync(cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Webhooks: messages could not be queued");
        }
    }

    private List<WebhookNews> DueBursts()
    {
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            var due = _bursts
                .Where(b => now - b.Value.Last >= timings.Quiet || now - b.Value.First >= timings.MaxWait)
                .ToList();
            foreach (var (tenant, _) in due)
                _bursts.Remove(tenant);
            return due.Select(b => WebhookPayloads.FilesAdded(b.Key, b.Value.Count, b.Value.Samples)).ToList();
        }
    }
}
