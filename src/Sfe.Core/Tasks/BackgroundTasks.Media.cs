using Otools.Net.Sfe.Core.FileTracking;

namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>The tasks reading the library's photos and music beyond scans (<see cref="MediaTasks"/>).</summary>
public sealed partial class BackgroundTasks
{
    private const string PhotoDetailsPurpose =
        "Reads the date taken, the camera and the place of the photos and videos that were indexed before SFE read "
        + "these details.";

    private const string MusicTagsPurpose =
        "Reads the artist, the album, the title and the other tags of the audio files that were indexed before SFE "
        + "read them.";

    private const string PictureHashesPurpose =
        "Makes the fingerprint of each picture from its thumbnail, so that similar pictures can be found. It runs by "
        + "itself after scans.";

    private TaskInfo DescribePhotoDetails(TaskRunSummary? last)
    {
        var status = media.PhotoDetails.Status;
        var detail =
            status.Running ? $"{status.Read:N0} of {status.Total:N0} photos and videos read"
            : last is null ? PhotoDetailsPurpose
            : LastResult(last);
        double? progress = status.Running && status.Total > 0 ? (double)status.Read / status.Total : null;
        return Counted(BackgroundTaskKind.PhotoDetails, status.Running ? status.Started : null, progress, detail, last);
    }

    private TaskInfo DescribeMusicTags(TaskRunSummary? last)
    {
        var status = media.MusicTags.Status;
        var detail =
            status.Running ? $"{status.Read:N0} of {status.Total:N0} audio files read"
            : last is null ? MusicTagsPurpose
            : LastResult(last);
        double? progress = status.Running && status.Total > 0 ? (double)status.Read / status.Total : null;
        return Counted(BackgroundTaskKind.MusicTags, status.Running ? status.Started : null, progress, detail, last);
    }

    private TaskInfo DescribePictureHashes(TaskRunSummary? last)
    {
        var status = media.PictureHashes.Status;
        var detail =
            status.Running ? $"{status.Hashed:N0} of {status.Total:N0} pictures done"
            : !thumbnails.IsEnabled ? "Needs thumbnails, which are turned off in Administration › Thumbnails."
            : !thumbnails.IsAvailable ? "ffmpeg can't be found."
            : last is null ? PictureHashesPurpose
            : LastResult(last);
        double? progress = status.Running && status.Total > 0 ? (double)status.Hashed / status.Total : null;
        return Counted(
            BackgroundTaskKind.PictureHashes,
            status.Running ? status.Started : null,
            progress,
            detail,
            last
        );
    }

    private TaskInfo DescribeSimilarPictures(TaskRunSummary? last)
    {
        var status = media.SimilarPictures.Status;
        var running = status.State == SimilarVideoState.Running;
        var detail = running
            ? status.Total > 0
                ? $"{status.Checked:N0} of {status.Total:N0} pictures read"
                : "Listing the pictures"
            : LastResult(last);
        double? progress = running && status.Total > 0 ? (double)status.Checked / status.Total : null;
        return Counted(BackgroundTaskKind.SimilarPictures, running ? status.Started : null, progress, detail, last);
    }

    /// <summary>A task started from the list or a schedule, cancelled while it runs.</summary>
    /// <param name="kind">The task.</param>
    /// <param name="runningSince">When the run going on started; null when none runs.</param>
    /// <param name="progress">The share done of the run going on, when known.</param>
    /// <param name="detail">What it is doing, or did last.</param>
    /// <param name="last">Its last run.</param>
    private static TaskInfo Counted(
        BackgroundTaskKind kind,
        DateTimeOffset? runningSince,
        double? progress,
        string detail,
        TaskRunSummary? last
    ) =>
        new(
            kind,
            runningSince is null ? TaskState.Idle : TaskState.Running,
            null,
            runningSince,
            progress,
            detail,
            CanStart: runningSince is null,
            CanCancel: runningSince is not null,
            CanSchedule: true,
            null,
            null,
            last
        );

    private TaskStartResult StartMedia(BackgroundTaskKind task, TaskTrigger trigger, int? scheduleId)
    {
        var started = task switch
        {
            BackgroundTaskKind.PhotoDetails => media.PhotoDetails.TryStart(trigger, scheduleId),
            BackgroundTaskKind.PictureHashes => media.PictureHashes.TryStart(trigger, scheduleId),
            BackgroundTaskKind.MusicTags => media.MusicTags.TryStart(trigger, scheduleId),
            _ => media.SimilarPictures.TryStart(trigger, scheduleId),
        };
        return started ? TaskStartResult.Started : TaskStartResult.AlreadyRunning;
    }
}
