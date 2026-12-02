using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>
/// Generates trickplay in the background for the videos of the configured folders, and serves it.
/// </summary>
/// <remarks>
/// <para>
/// Layout: <c>{CacheDirectory}/trickplay/{k[0..2]}/{k[2..4]}/{k[4..]}/</c> holds <c>info.json</c> and the sheets
/// <c>0.jpg</c>, <c>1.jpg</c>… (same keys as the thumbnails, <see cref="ThumbnailService.CacheKey(string)"/>).
/// <c>info.json</c> records the size and date of the video and the settings used, so a changed video or new settings
/// make it stale. A failure is recorded too, so that one broken file isn't sent to ffmpeg again on every pass.
/// </para>
/// <para>
/// Two loops run in <see cref="RunAsync"/>: passes over the folders (at start-up, when the settings change, every
/// <see cref="TrickplayOptions.RecheckHours"/> or on request), and the queue of videos opened in the player, which
/// don't wait for a pass to reach them. Each pass only reads <c>info.json</c> for videos that are done, so it is
/// cheap after the first one.
/// </para>
/// <para>
/// A pass first lists the videos to do (while the work on the first ones already runs), so that the waiting videos
/// can be shown: per file in the listings (<see cref="GetStates"/>) and as a list (<see cref="GetActivity"/>).
/// </para>
/// <para>
/// Each trickplay also gets <c>fingerprint.bin</c> (<see cref="VideoFingerprint"/>), read back from its sheets.
/// </para>
/// </remarks>
public sealed partial class TrickplayService : IDisposable
{
    /// <summary>The cache's folder of trickplay, in the thumbnails' cache.</summary>
    public const string FolderName = "trickplay";

    /// <summary>Paths one <see cref="GetStates"/> call may name.</summary>
    public const int MaxStatePaths = 5000;

    private const int RecentCount = 50;
    private const int MaxErrorLength = 300;

    private readonly LibraryPaths _paths;
    private readonly TrickplayCache _cache;
    private readonly TrickplayGenerator _generator;
    private readonly TrickplayVideos _videos;
    private readonly IOptionsMonitor<SfeOptions> _options;
    private readonly ILogger<TrickplayService> _logger;
    private readonly TaskHistory _history;
    private readonly IDisposable? _subscription;

    private readonly SemaphoreSlim _passSignal = new(0);
    private readonly SemaphoreSlim _queueSignal = new(0);
    private readonly PendingVideos _requested = new(); // opened in the player
    private readonly PendingVideos _pending = new(); // found by the current pass
    private readonly ConcurrentDictionary<string, DateTimeOffset> _running = new(LibraryPaths.PathComparer);
    private readonly Queue<TrickplayResult> _recent = new();
    private volatile bool _passRequested = true;
    private volatile bool _cancelRequested;
    private TaskTrigger _passTrigger = TaskTrigger.Automatic;
    private int? _passScheduleId;
    private DateTimeOffset? _passStarted;
    private DateTimeOffset? _nextPass;

    /// <summary>
    /// Cancelled (and replaced) by <see cref="Cancel"/>: stops the video of the player's queue being made.
    /// </summary>
    private CancellationTokenSource _queueWork = new();
    private volatile bool _discovering;
    private volatile CancellationTokenSource? _pass;
    private string _passSettings;
    private readonly FfmpegLimits _limits;
    private int _checked;
    private int _generated;
    private int _failed;
    private DateTimeOffset? _lastPassFinished;

    /// <summary>The service; it follows changes of the trickplay settings.</summary>
    public TrickplayService(
        LibraryPaths paths,
        TrickplayCache cache,
        TrickplayGenerator generator,
        TrickplayVideos videos,
        IOptionsMonitor<SfeOptions> options,
        TaskHistory history,
        FfmpegLimits limits,
        ILogger<TrickplayService> logger
    )
    {
        _history = history;
        _limits = limits;
        _paths = paths;
        _cache = cache;
        _generator = generator;
        _videos = videos;
        _options = options;
        _logger = logger;
        _passSettings = PassSettings(options.CurrentValue);
        _subscription = options.OnChange(OnOptionsChanged);
    }

    private TrickplayOptions Options => _options.CurrentValue.Trickplay;

    /// <inheritdoc cref="TrickplayOptions.RecheckHours"/>
    public int RecheckHours => Options.RecheckHours;

    /// <summary>Enabled and ffmpeg found.</summary>
    public bool IsAvailable => Options.Enabled && _generator.IsAvailable;

    /// <summary>The job's state and counts, as the tasks page shows them.</summary>
    public TrickplayStatus Status =>
        new(
            !Options.Enabled ? TrickplayState.Disabled
                : !_generator.IsAvailable ? TrickplayState.Unavailable
                : _pass is not null || !_running.IsEmpty || _requested.Count > 0 ? TrickplayState.Running
                : TrickplayState.Idle,
            _checked,
            _generated,
            _failed,
            _requested.Count,
            _pending.Count,
            _discovering,
            [.. _running.Keys.Select(Relative).Order(StringComparer.Ordinal)],
            _lastPassFinished,
            _pass is not null ? _passStarted : null,
            IsAvailable ? _nextPass : null
        );

    /// <summary>Status with the videos being processed and the first <paramref name="limit"/> waiting ones.</summary>
    public TrickplayActivity GetActivity(int limit)
    {
        List<TrickplayResult> recent;
        lock (_recent)
            recent = [.. _recent.Reverse()];
        return new TrickplayActivity(
            Status,
            [.. _running.Select(r => new TrickplayRunning(Relative(r.Key), r.Value)).OrderBy(r => r.Started)],
            [.. _requested.First(limit).Select(Relative)],
            [.. _pending.First(limit).Select(Relative)],
            recent
        );
    }

    /// <summary>
    /// States of the videos at <paramref name="relativePaths"/> (by the given path) that are waiting or being
    /// processed; the others are left out. Cost proportional to the paths named, not to the queue.
    /// </summary>
    public Dictionary<string, TrickplayFileState> GetStates(IEnumerable<string> relativePaths)
    {
        var states = new Dictionary<string, TrickplayFileState>(StringComparer.Ordinal);
        if (_running.IsEmpty && _requested.Count == 0 && _pending.Count == 0)
            return states;

        foreach (var path in relativePaths)
        {
            if (!_paths.TryResolve(path, out var full))
                continue;
            if (_running.ContainsKey(full))
                states[path] = TrickplayFileState.Running;
            else if (_requested.Contains(full) || _pending.Contains(full))
                states[path] = TrickplayFileState.Pending;
        }

        return states;
    }

    private string Relative(string fullPath) => _paths.ToRelative(fullPath) ?? fullPath;

    /// <summary>
    /// Stops the pass running and the video of the player's queue being made, and forgets the videos waiting; a
    /// pass asked for but not started yet is dropped too. The periodic passes go on as planned.
    /// </summary>
    /// <returns>false when there was nothing to stop.</returns>
    public bool Cancel()
    {
        var cancelled = _requested.Count > 0 || !_running.IsEmpty;
        _passRequested = false;
        if (_pass is { } pass)
        {
            _cancelRequested = true;
            try
            {
                pass.Cancel();
                cancelled = true;
            }
            catch (ObjectDisposedException)
            {
                // The pass just ended.
            }
        }

        _requested.Clear();
        Interlocked.Exchange(ref _queueWork, new CancellationTokenSource()).Cancel();
        if (cancelled)
            _logger.LogInformation("Trickplay cancelled");
        return cancelled;
    }

    /// <summary>Starts a pass over the folders now (after the current one, if one is running).</summary>
    /// <param name="trigger">What asks for it, for the run history.</param>
    /// <param name="scheduleId">Schedule asking for it, for the run history.</param>
    /// <returns>false when trickplay is disabled or ffmpeg is missing.</returns>
    public bool RequestPass(TaskTrigger trigger = TaskTrigger.Manual, int? scheduleId = null)
    {
        if (!IsAvailable)
            return false;
        _passTrigger = trigger;
        _passScheduleId = scheduleId;
        _passRequested = true;
        _passSignal.Release();
        return true;
    }

    /// <summary>
    /// Trickplay of a video, or null when there is none yet. A video of the configured folders without (current)
    /// trickplay is queued, ahead of the background pass: someone is watching it. Not with <paramref name="queue"/>
    /// false: a glance (hovering its thumbnail) only shows what is there.
    /// </summary>
    public TrickplayManifest? Get(string? relativePath, bool queue = true)
    {
        if (!Options.Enabled || !_paths.TryResolve(relativePath, out var source))
            return null;

        var video = new FileInfo(source);
        if (!video.Exists || !_videos.IsVideo(video))
            return null;

        var settings = Options;
        var info = TrickplayCache.ReadInfo(GetCacheFolder(source));
        if (TrickplayCache.IsFresh(info, video, settings))
            return info!.Manifest;

        if (queue && IsAvailable && _videos.IsInFolders(source, settings))
            Enqueue(source);

        // Made with other settings, but of this very file: its frames are still right until the new ones are ready.
        return info is { Manifest: not null } && TrickplayCache.SameSource(info, video) ? info.Manifest : null;
    }

    /// <returns>Path of sheet <paramref name="index"/> of a video, or null when there is no such sheet.</returns>
    public string? GetSheet(string? relativePath, int index)
    {
        if (index < 0 || !_paths.TryResolve(relativePath, out var source))
            return null;

        var sheet = Path.Combine(GetCacheFolder(source), $"{index}.jpg");
        return File.Exists(sheet) ? sheet : null;
    }

    /// <inheritdoc cref="TrickplayCache.GetCacheFolder"/>
    public string GetCacheFolder(string sourceFullPath) => _cache.GetCacheFolder(sourceFullPath);

    /// <inheritdoc cref="TrickplayCache.GetFingerprint"/>
    public VideoFingerprint? GetFingerprint(string sourceFullPath) => _cache.GetFingerprint(sourceFullPath);

    /// <summary>Background work, until <paramref name="stoppingToken"/> is cancelled (application shutdown).</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.WhenAll(PassLoopAsync(stoppingToken), QueueLoopAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private void Enqueue(string source)
    {
        if (_running.ContainsKey(source))
            return;
        // Waiting for the pass to reach it: moves ahead, someone is watching it.
        _pending.Remove(source);
        if (_requested.Add(source))
            _queueSignal.Release();
    }

    private async Task QueueLoopAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            await _queueSignal.WaitAsync(stoppingToken);
            while (_requested.TryTake(out var source))
            {
                if (!IsAvailable)
                    continue;
                // Cancel() stops the video being made, not the loop.
                using var work = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, _queueWork.Token);
                try
                {
                    await TryEnsureAsync(source, Options, work.Token);
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
            }
        }
    }

    private async Task TryEnsureAsync(string source, TrickplayOptions settings, CancellationToken cancellationToken)
    {
        var video = new FileInfo(source);
        if (!video.Exists)
            return;

        try
        {
            await EnsureAsync(video, settings, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Trickplay failed for {File}", source);
        }
    }

    private async Task EnsureAsync(FileInfo video, TrickplayOptions settings, CancellationToken cancellationToken)
    {
        var folder = GetCacheFolder(video.FullName);
        var info = TrickplayCache.ReadInfo(folder);
        if (TrickplayCache.IsFresh(info, video, settings) || !_running.TryAdd(video.FullName, DateTimeOffset.Now))
            return;

        var started = Stopwatch.GetTimestamp();
        try
        {
            var error = await _generator.GenerateAsync(video, folder, settings, cancellationToken);
            if (error is null)
                Interlocked.Increment(ref _generated);
            else
                Interlocked.Increment(ref _failed);
            Remember(
                new TrickplayResult(
                    Relative(video.FullName),
                    error is null,
                    error is { Length: > MaxErrorLength } ? error[..MaxErrorLength] + "…" : error,
                    DateTimeOffset.Now,
                    Stopwatch.GetElapsedTime(started).TotalSeconds
                )
            );
        }
        finally
        {
            _running.TryRemove(video.FullName, out _);
        }
    }

    private void Remember(TrickplayResult result)
    {
        lock (_recent)
        {
            _recent.Enqueue(result);
            while (_recent.Count > RecentCount)
                _recent.Dequeue();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscription?.Dispose();
        _passSignal.Dispose();
        _queueSignal.Dispose();
    }
}
