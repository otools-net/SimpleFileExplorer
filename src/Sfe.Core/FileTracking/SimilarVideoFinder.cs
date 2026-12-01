using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Trickplay;
using static Otools.Net.Sfe.Core.FileTracking.SimilarVideoGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Videos with the same pictures but other bytes: copies at another resolution, bitrate or codec, or trimmed, that
/// <see cref="DuplicateFinder"/> can't see. Compares the <see cref="VideoFingerprint"/>s of the indexed videos (made
/// with their trickplay) with <see cref="VideoMatcher"/>.
/// </summary>
/// <remarks>
/// A comparison reads one fingerprint per indexed video, so it runs in the background on request (like a scan) and
/// its groups are kept in memory until the next one: pages are cut from them.
/// </remarks>
public sealed class SimilarVideoFinder(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    TrickplayService trickplay,
    DuplicateFinder duplicates,
    IOptionsMonitor<SfeOptions> options,
    TaskHistory history,
    ILogger<SimilarVideoFinder> logger
) : IDisposable
{
    /// <summary>Under this, videos of one recording or of a still scene start to look alike.</summary>
    public const int LowestMinimumPercent = 50;

    private const int ReadParallelism = 4;

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private SimilarVideoState _state = SimilarVideoState.Idle;
    private int _checked;
    private int _total;
    private DateTimeOffset? _started;
    private DateTimeOffset? _finished;
    private string? _message;
    private int _runs;
    private Snapshot? _snapshot;

    /// <summary>
    /// The groups of a completed comparison; <see cref="Run"/> tells comparisons apart in page cursors.
    /// </summary>
    private sealed record Snapshot(
        int Run,
        IReadOnlyList<StoredGroup> Groups,
        int Videos,
        int Compared,
        int MinimumPercent
    );

    /// <summary>The comparison running; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    public SimilarVideoStatus Status
    {
        get
        {
            lock (_gate)
                return new SimilarVideoStatus(_state, _checked, _total, _started, _finished, _message);
        }
    }

    /// <summary>Starts comparing the indexed videos.</summary>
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

    private async Task RunAsync(int run, TaskTrigger trigger, int? scheduleId, CancellationToken cancellationToken)
    {
        // From here on, what the comparison logs goes into the run's log.
        var record = history.Begin(BackgroundTaskKind.SimilarVideos, null, trigger, scheduleId);
        string? summary = null;
        var settings = options.CurrentValue;
        var minimumPercent = Math.Clamp(settings.FileTracking.SimilarVideos.MinimumPercent, LowestMinimumPercent, 100);
        logger.LogInformation("Comparison of the videos started");
        SimilarVideoState outcome;
        string? message = null;
        try
        {
            summary = await CompareAsync(run, settings, minimumPercent, cancellationToken);
            outcome = SimilarVideoState.Completed;
        }
        catch (OperationCanceledException) when (!_shutdown.IsCancellationRequested)
        {
            logger.LogInformation("Comparison of the videos cancelled");
            outcome = SimilarVideoState.Cancelled;
        }
        catch (OperationCanceledException)
        {
            // Application shutdown.
            outcome = SimilarVideoState.Idle;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Comparison of the videos failed");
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

    /// <summary>Compares the indexed videos and keeps their groups for the pages.</summary>
    /// <returns>The summary of the run.</returns>
    private async Task<string> CompareAsync(
        int run,
        SfeOptions settings,
        int minimumPercent,
        CancellationToken cancellationToken
    )
    {
        var videos = await LoadVideosAsync(settings, cancellationToken);
        lock (_gate)
            _total = videos.Count;

        var fingerprints = ReadFingerprints(videos, cancellationToken);
        var groups = SimilarVideoGroups.Find(videos, fingerprints, minimumPercent, out var compared, cancellationToken);
        _snapshot = new Snapshot(run, groups, videos.Count, compared, minimumPercent);
        logger.LogInformation(
            "Comparison of the videos finished: {Compared} of {Videos} videos compared, "
                + "{Groups} groups of similar videos",
            compared,
            videos.Count,
            groups.Count
        );
        return $"{compared:N0} of {videos.Count:N0} videos compared, {groups.Count:N0} groups of similar videos";
    }

    /// <summary>The indexed videos; rows of another root (the setting changed) are left out.</summary>
    private async Task<List<(int Id, string FullName, long Size)>> LoadVideosAsync(
        SfeOptions settings,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Files.AsNoTracking()
            .Where(SearchPredicateBuilder.HasExtension<FileEntry>(settings.FileTypes.Videos))
            .Select(f => new
            {
                f.Id,
                f.FullName,
                f.Size,
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Where(r => paths.ToRelative(r.FullName) is not null).Select(r => (r.Id, r.FullName, r.Size))];
    }

    /// <summary>The fingerprint of each video, null where it has none; counts them in the status.</summary>
    private VideoFingerprint?[] ReadFingerprints(
        List<(int Id, string FullName, long Size)> videos,
        CancellationToken cancellationToken
    )
    {
        var fingerprints = new VideoFingerprint?[videos.Count];
        Parallel.For(
            0,
            videos.Count,
            new ParallelOptions { MaxDegreeOfParallelism = ReadParallelism, CancellationToken = cancellationToken },
            i =>
            {
                fingerprints[i] = trickplay.GetFingerprint(videos[i].FullName);
                Interlocked.Increment(ref _checked);
            }
        );
        return fingerprints;
    }

    private static TaskOutcome ToTaskOutcome(SimilarVideoState outcome) =>
        outcome switch
        {
            SimilarVideoState.Completed => TaskOutcome.Completed,
            SimilarVideoState.Cancelled => TaskOutcome.Cancelled,
            SimilarVideoState.Failed => TaskOutcome.Failed,
            _ => TaskOutcome.Interrupted,
        };

    /// <param name="relativeDirectory">Only groups with a video in this folder (or below) are listed; empty for
    /// all.</param>
    /// <param name="after"><see cref="SimilarVideoResults.Next"/> of the previous page; null for the first one.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): the other videos are left out of the groups, and groups with
    /// fewer than two left out of the list; null = everywhere.
    /// </param>
    /// <returns>null when <paramref name="relativeDirectory"/> is invalid, or <paramref name="after"/> is not a page of
    /// the last comparison.</returns>
    public async Task<SimilarVideoResults?> FindAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (!paths.TryResolve(relativeDirectory, out var directory))
            return null;

        var status = Status;
        var snapshot = _snapshot;
        var path = paths.ToRelative(directory) ?? string.Empty;
        var trickplayEnabled = options.CurrentValue.Trickplay.Enabled;
        if (snapshot is null)
        {
            return after is null
                ? new SimilarVideoResults(path, status, null, [], false, null, trickplayEnabled)
                : null;
        }

        var start = 0;
        if (after is not null && !TryReadCursor(after, snapshot, out start))
            return null;

        var groups = GroupsShown(snapshot, directory, path, visible);
        var pageSize = Math.Clamp(
            limit ?? options.CurrentValue.FileTracking.Duplicates.GroupsPerPage,
            1,
            DuplicateFinder.MaxGroupsPerPage
        );
        var page = groups.Skip(start).Take(pageSize).ToList();

        var summary = after is null ? Summarize(groups, snapshot) : null;
        var results = await LoadAsync(page, cancellationToken);
        var hasMore = start + page.Count < groups.Count;
        return new SimilarVideoResults(
            Path: path,
            Status: status,
            Summary: summary,
            Groups: results,
            HasMore: hasMore,
            Next: hasMore ? $"{snapshot.Run}:{start + page.Count}" : null,
            TrickplayEnabled: trickplayEnabled
        );
    }

    /// <summary>Reads a page cursor, <c>run:start</c>.</summary>
    /// <returns>false when it is not one of <paramref name="snapshot"/>'s comparison.</returns>
    private static bool TryReadCursor(string after, Snapshot snapshot, out int start)
    {
        start = 0;
        var colon = after.IndexOf(':');
        return colon > 0
            && int.TryParse(after.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var run)
            && run == snapshot.Run
            && int.TryParse(after.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out start);
    }

    /// <summary>The groups with a video in <paramref name="directory"/>, cut to what the asker may see.</summary>
    private IReadOnlyList<StoredGroup> GroupsShown(
        Snapshot snapshot,
        string directory,
        string path,
        PathFilter? visible
    )
    {
        var prefix = Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;
        var groups = path is ""
            ? snapshot.Groups
            :
            [
                .. snapshot.Groups.Where(g =>
                    g.Videos.Any(v => v.FullName.StartsWith(prefix, LibraryPaths.PathComparison))
                ),
            ];
        if (visible is { IsEverything: false })
            groups = [.. groups.Select(g => Visible(g, visible)).OfType<StoredGroup>()];
        return groups;
    }

    private static SimilarVideoSummary Summarize(IReadOnlyList<StoredGroup> groups, Snapshot snapshot) =>
        new(
            groups.Count,
            groups.Sum(g => g.Videos.Count),
            groups.Sum(g => g.WastedBytes),
            snapshot.Videos,
            snapshot.Compared,
            snapshot.MinimumPercent
        );

    /// <summary>The group with only the videos the asker may see; null when fewer than two are left.</summary>
    private StoredGroup? Visible(StoredGroup group, PathFilter visible)
    {
        var videos = group
            .Videos.Where(v => paths.ToRelative(v.FullName) is { } relative && visible.Includes(relative))
            .ToList();
        if (videos.Count == group.Videos.Count)
            return group;
        return videos.Count < 2 ? null : SimilarVideoGroups.Of(videos);
    }

    /// <summary>
    /// The groups' videos as they are indexed now, with their tags; videos no longer indexed are left out.
    /// </summary>
    private async Task<List<SimilarVideoGroup>> LoadAsync(List<StoredGroup> page, CancellationToken cancellationToken)
    {
        List<int> ids = [.. page.SelectMany(g => g.Videos.Take(DuplicateFinder.MaxFilesPerGroup)).Select(v => v.Id)];
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Files.AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .Select(f => new
            {
                f.Id,
                f.FullName,
                f.Extension,
                f.Size,
                f.LastWriteTime,
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
            })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);

        var results = new List<SimilarVideoGroup>(page.Count);
        foreach (var group in page)
        {
            List<SimilarVideo> videos = [];
            foreach (var video in group.Videos.Take(DuplicateFinder.MaxFilesPerGroup))
            {
                if (
                    rows.TryGetValue(video.Id, out var row)
                    && string.Equals(row.FullName, video.FullName, LibraryPaths.PathComparison)
                    && duplicates.ToItem(
                        row.FullName,
                        row.Extension,
                        row.Size,
                        row.LastWriteTime,
                        TagService.Summaries(graph, row.TagIds)
                    )
                        is { } item
                )
                {
                    videos.Add(new SimilarVideo(item, video.Match, video.Duration));
                }
            }

            if (videos.Count > 1)
                results.Add(new SimilarVideoGroup(group.Videos.Count, group.WastedBytes, videos));
        }

        return results;
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
    }
}
