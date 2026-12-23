using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Tasks;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// A comparison of indexed files that look alike (<see cref="SimilarVideoFinder"/>): it reads something per indexed
/// file, so it runs in the background on request (like a scan), and its groups are kept in memory until the next one:
/// pages are cut from them (<c>SimilarComparison.Pages.cs</c>).
/// </summary>
public abstract partial class SimilarComparison : IDisposable
{
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private readonly BackgroundTaskKind _kind;
    private readonly string _things;
    private CancellationTokenSource? _current;
    private SimilarVideoState _state = SimilarVideoState.Idle;
    private int _checked;
    private int _total;
    private DateTimeOffset? _started;
    private DateTimeOffset? _finished;
    private string? _message;
    private int _runs;
    private Snapshot? _snapshot;

    /// <param name="services">The index, the library, the settings and the run history.</param>
    /// <param name="kind">The task its runs are written as.</param>
    /// <param name="things">What it compares, plural, for the log ("videos").</param>
    /// <param name="logger">Its log.</param>
    private protected SimilarComparison(
        SimilarComparisonServices services,
        BackgroundTaskKind kind,
        string things,
        ILogger logger
    )
    {
        Services = services;
        Logger = logger;
        _kind = kind;
        _things = things;
    }

    private protected SimilarComparisonServices Services { get; }

    private protected ILogger Logger { get; }

    /// <summary>
    /// The groups of a completed comparison; <see cref="Run"/> tells comparisons apart in page cursors.
    /// </summary>
    /// <param name="Run">The comparison's number since the start.</param>
    /// <param name="Groups">Its groups, most space to win back first.</param>
    /// <param name="Files">Files of the kind compared in the whole library.</param>
    /// <param name="Compared">Of those, the files that could be compared.</param>
    /// <param name="MinimumPercent">Match the comparison grouped files from.</param>
    private protected sealed record Snapshot(
        int Run,
        IReadOnlyList<StoredGroup> Groups,
        int Files,
        int Compared,
        int MinimumPercent
    );

    /// <summary>The comparison running; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>The comparison running, or the last one.</summary>
    public SimilarVideoStatus Status
    {
        get
        {
            lock (_gate)
                return new SimilarVideoStatus(_state, _checked, _total, _started, _finished, _message);
        }
    }

    /// <summary>The groups of the last comparison completed; null before any.</summary>
    private protected Snapshot? LastSnapshot => Volatile.Read(ref _snapshot);

    /// <summary>Starts comparing the indexed files.</summary>
    /// <returns>false when a comparison is already running.</returns>
    public bool TryStart(TaskTrigger trigger = TaskTrigger.Manual, int? scheduleId = null)
    {
        lock (_gate)
        {
            if (_state == SimilarVideoState.Running)
                return false;
            _state = SimilarVideoState.Running;
            _checked = 0;
            _total = 0;
            _started = DateTimeOffset.Now;
            _finished = null;
            _message = null;
            var run = ++_runs;
            _current?.Dispose();
            _current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            var token = _current.Token;
            Completion = Task.Run(() => RunAsync(run, trigger, scheduleId, token), CancellationToken.None);
            return true;
        }
    }

    /// <summary>Stops the comparison running; the groups of the previous one stay.</summary>
    /// <returns>false when none runs.</returns>
    public bool Cancel()
    {
        lock (_gate)
        {
            if (_state != SimilarVideoState.Running)
                return false;
            _current?.Cancel();
            return true;
        }
    }

    /// <summary>
    /// Compares the indexed files, counting them in the status (<see cref="SetTotal"/>, <see cref="CountChecked"/>),
    /// and keeps their groups for the pages (<see cref="Publish"/>).
    /// </summary>
    /// <param name="run">The comparison's number, for <see cref="Snapshot.Run"/>.</param>
    /// <param name="cancellationToken">Stops the comparison.</param>
    /// <returns>The summary of the run.</returns>
    private protected abstract Task<string> CompareAsync(int run, CancellationToken cancellationToken);

    /// <summary>The files the comparison running looks at.</summary>
    private protected void SetTotal(int total)
    {
        lock (_gate)
            _total = total;
    }

    /// <summary>Counts files read by the comparison running.</summary>
    private protected void CountChecked(int files = 1) => Interlocked.Add(ref _checked, files);

    /// <summary>Makes a comparison's groups the ones listed.</summary>
    private protected void Publish(Snapshot snapshot) => Volatile.Write(ref _snapshot, snapshot);

    private async Task RunAsync(int run, TaskTrigger trigger, int? scheduleId, CancellationToken cancellationToken)
    {
        // From here on, what the comparison logs goes into the run's log.
        var record = Services.History.Begin(_kind, null, trigger, scheduleId);
        string? summary = null;
        Logger.LogInformation("Comparison of the {Things} started", _things);
        SimilarVideoState outcome;
        string? message = null;
        try
        {
            summary = await CompareAsync(run, cancellationToken);
            outcome = SimilarVideoState.Completed;
        }
        catch (OperationCanceledException) when (!_shutdown.IsCancellationRequested)
        {
            Logger.LogInformation("Comparison of the {Things} cancelled", _things);
            outcome = SimilarVideoState.Cancelled;
        }
        catch (OperationCanceledException)
        {
            // Application shutdown.
            outcome = SimilarVideoState.Idle;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Comparison of the {Things} failed", _things);
            outcome = SimilarVideoState.Failed;
            message = ex.Message;
        }

        lock (_gate)
        {
            _state = outcome;
            _message = message;
            _finished = DateTimeOffset.Now;
        }

        await record.CompleteAsync(ToTaskOutcome(outcome), summary ?? message);
    }

    private static TaskOutcome ToTaskOutcome(SimilarVideoState outcome) =>
        outcome switch
        {
            SimilarVideoState.Completed => TaskOutcome.Completed,
            SimilarVideoState.Cancelled => TaskOutcome.Cancelled,
            SimilarVideoState.Failed => TaskOutcome.Failed,
            _ => TaskOutcome.Interrupted,
        };

    /// <summary>Stops the comparison running.</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
        GC.SuppressFinalize(this);
    }
}
