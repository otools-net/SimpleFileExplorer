using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>
/// What the library keeps by path, besides its index, following a move: settings naming folders, task schedules,
/// default tags (and those of the new place given to the files moved), previous versions in the trash, the lines of the
/// activity.
/// </summary>
public sealed class LibraryPathMoves(
    IDbContextFactory<SfeDbContext> dbFactory,
    SettingsService settings,
    FolderDefaultTags defaultTags,
    ActivityStore activity,
    ActivityRecorder recorder,
    ILogger<PathMoves> logger
)
{
    internal async Task MoveSettingsAsync(PathMove move, CancellationToken cancellationToken)
    {
        var keys = await settings.MoveFolderPathsAsync(
            move.FromRelative,
            move.ToRelative,
            cancellationToken: cancellationToken
        );
        if (keys.Count > 0)
        {
            logger.LogInformation(
                "Settings {Keys} follow {From} to {To}",
                string.Join(", ", keys),
                move.FromRelative,
                move.ToRelative
            );
        }
    }

    /// <summary>Schedules scanning the folder (or one below it) scan it at its new place.</summary>
    internal async Task MoveSchedulesAsync(PathMove move, CancellationToken cancellationToken)
    {
        var (from, to) = (move.FromRelative, move.ToRelative);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // A few schedules per library: read them all and compare as the file system does.
        var schedules = await db
            .TaskSchedules.Where(s => s.Path != null && s.Path != "")
            .ToListAsync(cancellationToken);
        foreach (var schedule in schedules)
        {
            if (
                LibraryPaths.NormalizeRelative(schedule.Path) is { Length: > 0 } path
                && FolderPolicy.IsSameOrBelow(path, from)
            )
            {
                schedule.Path = to + path[from.Length..];
            }
        }
        if (await db.SaveChangesAsync(cancellationToken) is var changed and > 0)
            logger.LogInformation("{Count} task schedules follow {From} to {To}", changed, from, to);
    }

    /// <summary>A rename by <paramref name="actor"/> kept in the activity.</summary>
    internal void Renamed(FileActor actor, string from, string to, bool isFolder) =>
        recorder.Item(ActivityKind.Renamed, actor, new ActivityItem(to, isFolder), Path.GetFileName(from));

    /// <summary>The lines of the activity of a moved folder and of the folders below it.</summary>
    internal Task MoveActivityAsync(PathMove move, CancellationToken cancellationToken) =>
        activity.FollowAsync(move.From, move.To, cancellationToken);

    /// <summary>The default tags of a moved folder and of the folders below it.</summary>
    internal Task MoveDefaultTagsAsync(PathMove move, CancellationToken cancellationToken) =>
        defaultTags.MoveAsync(move.FromRelative, move.ToRelative, cancellationToken);

    /// <summary>Moved into another folder: its files get the default tags of their new place.</summary>
    internal Task ApplyDefaultTagsAsync(PathMove move, CancellationToken cancellationToken) =>
        defaultTags.ApplyAfterMoveAsync(move.From, move.To, move.IsFolder, cancellationToken);

    /// <summary>
    /// The previous versions kept in the trash (<see cref="PreviousVersions"/>) follow their file: they are few (the
    /// trash is purged), so all are read and compared as the file system does. Deleted entries keep where they were.
    /// </summary>
    internal async Task MoveVersionsAsync(PathMove move, CancellationToken cancellationToken)
    {
        var (from, to) = (move.FromRelative, move.ToRelative);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var versions = await db
            .TrashEntries.Where(t => t.Kind == TrashEntryKind.PreviousVersion)
            .ToListAsync(cancellationToken);
        foreach (var version in versions.Where(v => FolderPolicy.IsSameOrBelow(v.Path, from)))
            version.Path = to + version.Path[from.Length..];
        if (await db.SaveChangesAsync(cancellationToken) is var changed and > 0)
            logger.LogInformation("{Count} previous versions follow {From} to {To}", changed, from, to);
    }

    /// <summary>The default tags of a folder merged into another, and of the folders below it, forgotten.</summary>
    internal Task ForgetDefaultTagsAsync(string relative, CancellationToken cancellationToken) =>
        defaultTags.TakeTreeAsync(relative, cancellationToken);
}
