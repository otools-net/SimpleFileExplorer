namespace Otools.Net.Sfe.Core.Sync;

/// <summary>
/// How a sync run goes, counted as it walks (agents/docs/features/sync-jobs.md); only the first
/// <see cref="KeptProblems"/> problems are kept with their paths (the run's log has the others).
/// </summary>
public sealed class SyncProgress
{
    public const int KeptProblems = 100;

    private readonly Lock _gate = new();
    private readonly List<SyncProblem> _problems = [];
    private int _copied;
    private int _replaced;
    private int _adopted;
    private int _unchanged;
    private int _conflicts;
    private int _failed;
    private int _leftOut;

    public DateTimeOffset Started { get; } = DateTimeOffset.Now;

    /// <summary>The folder compared now, relative to the job's folders.</summary>
    public string? Folder { get; set; }

    public void Count(SyncAction action)
    {
        switch (action)
        {
            case SyncAction.Copy:
                Interlocked.Increment(ref _copied);
                break;
            case SyncAction.Replace:
                Interlocked.Increment(ref _replaced);
                break;
            case SyncAction.Adopt:
                Interlocked.Increment(ref _adopted);
                break;
            case SyncAction.Unchanged:
                Interlocked.Increment(ref _unchanged);
                break;
        }
    }

    /// <summary>A file changed at the target since the job wrote it (or a folder in its place): left alone.</summary>
    public void Conflict(string path, string message) =>
        Problem(ref _conflicts, path, SyncProblemKind.Conflict, message);

    /// <summary>A file or folder that could not be read, compared or written.</summary>
    public void Fail(string path, string message) => Problem(ref _failed, path, SyncProblemKind.Failed, message);

    /// <summary>A file with nothing to copy (an online document).</summary>
    public void LeaveOut(string path, string message) => Problem(ref _leftOut, path, SyncProblemKind.LeftOut, message);

    /// <summary>The counts so far, with the first problems.</summary>
    public SyncCounts Counts()
    {
        lock (_gate)
        {
            return new SyncCounts(
                _copied,
                _replaced,
                _adopted,
                _unchanged,
                _conflicts,
                _failed,
                _leftOut,
                [.. _problems]
            );
        }
    }

    private void Problem(ref int count, string path, SyncProblemKind kind, string message)
    {
        Interlocked.Increment(ref count);
        lock (_gate)
        {
            if (_problems.Count < KeptProblems)
                _problems.Add(new SyncProblem(path, kind, message));
        }
    }
}
