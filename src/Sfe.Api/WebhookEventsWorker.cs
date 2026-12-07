using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Webhooks;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Tells the server's webhooks what happens in one library (one per library, agents/docs/features/webhooks.md): runs
/// of its tasks that ended, files its scans found and files SFE added to it. Paths go as the library names them, with
/// where links really lead, so that each webhook's account is checked against both.
/// </summary>
public sealed class WebhookEventsWorker(
    TaskEndings endings,
    ScanCoordinator scans,
    DirectoryIndexer indexer,
    LibraryPaths paths,
    TenantBinding tenant,
    WebhookTriggers triggers
) : IHostedService
{
    private int TenantId => tenant.TenantId ?? 0;

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        endings.Ended += OnEnded;
        scans.FilesFound += OnFiles;
        indexer.FilesAdded += OnFiles;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        endings.Ended -= OnEnded;
        scans.FilesFound -= OnFiles;
        indexer.FilesAdded -= OnFiles;
        return Task.CompletedTask;
    }

    private void OnEnded(TaskEnding ending)
    {
        var run = ending.Run;
        var scanned =
            run.Task == BackgroundTaskKind.Scan && run.Path is { } folder && paths.TryResolve(folder, out var full)
                ? PathOf(full)
                : null;
        triggers.TaskEnded(TenantId, run, scanned);
    }

    private void OnFiles(NewFiles files) =>
        triggers.FilesAdded(TenantId, files.Count, files.Samples.Select(PathOf).OfType<WebhookPath>().ToList());

    /// <summary>The path as the library names it and where it really is; null when either is outside it.</summary>
    private WebhookPath? PathOf(string fullPath)
    {
        if (paths.ToRelative(fullPath) is not { } relative)
            return null;
        string? real;
        try
        {
            real = paths.RealRelative(fullPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            real = relative;
        }
        if (real is null)
            return null;
        return new WebhookPath(relative, LibraryPaths.PathComparer.Equals(real, relative) ? null : real);
    }
}
