using System.Collections.Concurrent;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Core.Transfers.LibrarySide;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>
/// A run of a saved sync job as <see cref="SyncRunner.Start"/> takes it: the job, its two sides already opened for
/// the run (it disposes them), and who runs it.
/// </summary>
public sealed record SyncStart
{
    /// <summary>The job as saved (not tracked).</summary>
    public required SyncJob Job { get; init; }

    /// <summary>The side the job reads from.</summary>
    public required ITransferEndpoint Source { get; init; }

    /// <summary>The side the job writes into.</summary>
    public required ITransferEndpoint Target { get; init; }

    /// <summary>The account the run acts for (its owner, for a scheduled run).</summary>
    public required FileActor Actor { get; init; }

    /// <summary>The person's access in the library, read again as the run goes (as file jobs read it).</summary>
    public required IFileJobAccess Access { get; init; }

    /// <summary>The partial files the library's side writes (given to <see cref="LibraryTransfers.Open"/>).</summary>
    public ConcurrentBag<string> Partials { get; init; } = [];

    /// <summary>Told the id of a connection whose sign-in ended, to mark it.</summary>
    public Func<int, Task>? SignInEnded { get; init; }

    /// <summary>How the history names the source (never an e-mail): "the library", or the connection.</summary>
    public string SourceText { get; init; } = "the library";

    /// <summary>How the history names the target.</summary>
    public string TargetText { get; init; } = "the library";

    /// <summary>How names of the source compare (its rule for case).</summary>
    public StringComparison SourceNames { get; init; } = StringComparison.OrdinalIgnoreCase;

    /// <summary>How names of the target compare.</summary>
    public StringComparison TargetNames { get; init; } = StringComparison.OrdinalIgnoreCase;

    /// <summary>Writes nothing: lists what the run would copy, replace and delete.</summary>
    public bool DryRun { get; init; }

    /// <summary>A mirror's deletes go ahead past the guards (an unread source folder still holds them).</summary>
    public bool AllowDeletes { get; init; }

    /// <summary>What started the run, for the task history: someone, or a schedule.</summary>
    public TaskTrigger Trigger { get; init; } = TaskTrigger.Manual;

    /// <summary>The schedule that started it.</summary>
    public int? ScheduleId { get; init; }

    /// <summary>The largest file that may go into a connection (<c>Files:Uploads:MaxFileSizeMegabytes</c>).</summary>
    public int? MaxFileMegabytes { get; internal init; }

    /// <summary>Where a dry run writes its list (<see cref="SyncFiles.DryRunList"/>).</summary>
    internal string? ListFile { get; init; }

    /// <summary>Where a mirror run keeps what it deletes after the walk (<see cref="SyncFiles.Deletes"/>).</summary>
    internal string? DeletesFile { get; init; }
}
