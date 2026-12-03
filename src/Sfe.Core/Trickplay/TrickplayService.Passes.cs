using System.Text.Json;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>
/// The passes of <see cref="TrickplayService"/> over the configured folders: when they run, what they find to do, the
/// workers that make it, and a pass started again when its settings change.
/// </summary>
public sealed partial class TrickplayService
{
    private async Task PassLoopAsync(CancellationToken stoppingToken)
    {
        var nextPass = DateTimeOffset.MaxValue;
        while (true)
        {
            stoppingToken.ThrowIfCancellationRequested();
            if (!IsAvailable)
            {
                // Woken up by a settings change.
                await _passSignal.WaitAsync(stoppingToken);
                continue;
            }

            if (_passRequested || DateTimeOffset.UtcNow >= nextPass)
            {
                var (trigger, scheduleId) = _passRequested
                    ? (_passTrigger, _passScheduleId)
                    : (TaskTrigger.Automatic, null);
                _passRequested = false;
                _passTrigger = TaskTrigger.Automatic;
                _passScheduleId = null;
                _nextPass = null;
                await PassAsync(trigger, scheduleId, stoppingToken);
                var hours = Options.RecheckHours;
                nextPass = hours > 0 ? DateTimeOffset.UtcNow.AddHours(hours) : DateTimeOffset.MaxValue;
                _nextPass = hours > 0 ? nextPass : null;
                continue;
            }

            var wait =
                nextPass == DateTimeOffset.MaxValue ? Timeout.InfiniteTimeSpan : nextPass - DateTimeOffset.UtcNow;
            if (wait == Timeout.InfiniteTimeSpan || wait > TimeSpan.Zero)
                await _passSignal.WaitAsync(wait > TimeSpan.FromDays(1) ? TimeSpan.FromDays(1) : wait, stoppingToken);
        }
    }

    private async Task PassAsync(TaskTrigger trigger, int? scheduleId, CancellationToken stoppingToken)
    {
        using var pass = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var found = new SemaphoreSlim(0);
        var settings = Options;
        var workers = Math.Max(1, settings.Parallelism);
        Begin(pass);
        // From here on, what the pass logs goes into the run's log.
        var run = _history.Begin(BackgroundTaskKind.Trickplay, null, trigger, scheduleId);
        var outcome = TaskOutcome.Interrupted;
        string? note = null;
        _logger.LogInformation("Trickplay pass started");
        try
        {
            await DiscoverAndWorkAsync(settings, found, workers, pass.Token);
            _lastPassFinished = DateTimeOffset.Now;
            _logger.LogInformation(
                "Trickplay pass finished: {Checked} videos checked, {Generated} generated, {Failed} failed",
                _checked,
                _generated,
                _failed
            );
            outcome = TaskOutcome.Completed;
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested && _cancelRequested)
        {
            _logger.LogInformation("Trickplay pass cancelled");
            outcome = TaskOutcome.Cancelled;
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            // The settings changed: the loop starts a new pass with them (see OnOptionsChanged).
            _logger.LogInformation("Trickplay pass interrupted by a settings change");
            outcome = TaskOutcome.Cancelled;
            note = "Interrupted by a change of settings: a new pass follows.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Trickplay pass failed");
            outcome = TaskOutcome.Failed;
            note = ex.Message;
        }
        finally
        {
            await run.CompleteAsync(outcome, PassSummary(note));
            _discovering = false;
            _pending.Clear();
            _pass = null;
        }
    }

    /// <summary>Starts counting a new pass.</summary>
    private void Begin(CancellationTokenSource pass)
    {
        _checked = 0;
        _generated = 0;
        _failed = 0;
        _discovering = true;
        _cancelRequested = false;
        _passStarted = DateTimeOffset.Now;
        _pass = pass;
    }

    /// <summary>
    /// One task lists the videos to do (cheap: only their info.json is read), the workers take them in order.
    /// </summary>
    private async Task DiscoverAndWorkAsync(
        TrickplayOptions settings,
        SemaphoreSlim found,
        int workers,
        CancellationToken cancellationToken
    )
    {
        var discovery = Task.Run(() => Discover(settings, found, workers, cancellationToken), cancellationToken);
        await Task.WhenAll([
            discovery,
            .. Enumerable.Range(0, workers).Select(_ => WorkAsync(settings, found, cancellationToken)),
        ]);
    }

    /// <summary>The summary of the pass's run: its counts, after why it stopped when it did not complete.</summary>
    private string PassSummary(string? note)
    {
        var counts = $"{_checked:N0} videos checked, {_generated:N0} created, {_failed:N0} failed";
        return note is null ? counts : $"{note}. {counts}";
    }

    /// <summary>
    /// Adds the videos of the pass without (current) trickplay to <see cref="_pending"/>, one signal each.
    /// </summary>
    private void Discover(
        TrickplayOptions settings,
        SemaphoreSlim found,
        int workers,
        CancellationToken cancellationToken
    )
    {
        try
        {
            foreach (var video in _videos.Enumerate(settings, cancellationToken))
            {
                Interlocked.Increment(ref _checked);
                var source = video.FullName;
                var folder = GetCacheFolder(source);
                var info = TrickplayCache.ReadInfo(folder);
                if (
                    !TrickplayCache.IsFresh(info, video, settings)
                    && !_running.ContainsKey(source)
                    && !_requested.Contains(source)
                    && _pending.Add(source)
                )
                {
                    found.Release();
                }
            }
        }
        finally
        {
            // Every worker wakes up to see that nothing more is coming.
            _discovering = false;
            found.Release(workers);
        }
    }

    private async Task WorkAsync(TrickplayOptions settings, SemaphoreSlim found, CancellationToken cancellationToken)
    {
        while (true)
        {
            // Read before looking at the queue: once discovery is over, nothing is added to it any more.
            var complete = !_discovering;
            if (_pending.TryTake(out var source))
            {
                // Every library's passes together make at most Parallelism videos at once (FfmpegLimits).
                var gate = _limits.Trickplay(settings.Parallelism);
                await gate.WaitAsync(cancellationToken);
                try
                {
                    await TryEnsureAsync(source, settings, cancellationToken);
                }
                finally
                {
                    gate.Release();
                }

                continue;
            }

            if (complete)
                return;
            // Extra signals (videos moved to the player's queue) only cost a turn of the loop.
            await found.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Settings that decide which videos a pass handles, and how.</summary>
    private static string PassSettings(SfeOptions o) =>
        JsonSerializer.Serialize(
            new
            {
                o.Trickplay,
                o.FileTypes.Videos,
                o.Scan.IgnoredDirectories,
                o.ShowHiddenItems,
            }
        );

    private void OnOptionsChanged(SfeOptions options, string? name)
    {
        var settings = PassSettings(options);
        if (Interlocked.Exchange(ref _passSettings, settings) == settings)
            return;

        // Restarted with the new settings: videos already done are skipped quickly.
        _passTrigger = TaskTrigger.Automatic;
        _passScheduleId = null;
        _passRequested = true;
        try
        {
            _pass?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The pass just ended.
        }

        _passSignal.Release();
    }
}
