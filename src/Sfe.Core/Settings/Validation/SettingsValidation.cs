using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings.Models;
using static Otools.Net.Sfe.Core.Settings.SettingsService;

namespace Otools.Net.Sfe.Core.Settings.Validation;

/// <summary>
/// The checks of settings before they are saved (<see cref="SettingsService.Validate"/>), group by group in the order
/// the settings dialog shows them; each key keeps its first message.
/// </summary>
internal static class SettingsValidation
{
    public static Dictionary<string, string[]> Errors(EditableSettings s)
    {
        var errors = new SettingErrors();
        Addresses(s, errors);
        Pages(s, errors);
        Scan(s, errors);
        FileTypes(s, errors);
        ViewingChecks.Thumbnails(s, errors);
        ViewingChecks.Trickplay(s, errors);
        ViewingChecks.Playback(s, errors);
        FileTracking(s, errors);
        Records(s, errors);
        Files(s, errors);
        KeepAlive(s, errors);
        foreach (
            var (key, message) in s
                .Connections.Errors()
                .Concat(s.Security.Errors())
                .Concat(s.Mail.Errors())
                .Concat(s.Shares.Errors())
                .Concat(s.SingleSignOn.Errors())
                .Concat(s.ProxySignIn.Errors())
                .Concat(s.Branding.Errors())
        )
        {
            errors.Check(false, key, message);
        }

        ViewingChecks.Appearance(s, errors);
        ViewingChecks.Reading(s, errors);
        return errors.All;
    }

    private static void Addresses(EditableSettings s, SettingErrors errors)
    {
        errors.Check(
            s.DataServer is null || DataServerUrl.IsValid(s.DataServer),
            "dataServer",
            "The data server must be an http:// or https:// address (optionally with {url} or {encodedUrl}), or empty."
        );
        errors.Check(
            s.PublicAddress is null || PublicAddresses.IsAddress(s.PublicAddress),
            "publicAddress",
            "The address where people open SFE, starting with https:// (https://files.example.com/)."
        );
    }

    private static void Pages(EditableSettings s, SettingErrors errors)
    {
        foreach (var (pages, key) in new (PageSettings, string)[] { (s.Browse, "browse"), (s.Search, "search") })
        {
            errors.Range(pages.MaxPageSize, 1, MaxPageSize, $"{key}.maxPageSize", "The largest page");
            errors.Range(
                pages.DefaultPageSize,
                1,
                Math.Max(1, pages.MaxPageSize),
                $"{key}.defaultPageSize",
                "The page size"
            );
        }

        errors.Range(
            s.Browse.FolderPictures,
            0,
            LibraryBrowser.MaxFolderPictures,
            "browse.folderPictures",
            "Pictures per folder"
        );
        errors.Range(
            s.Browse.ImageHighResolutionPixels,
            1,
            MaxHighResolutionPixels,
            "browse.imageHighResolutionPixels",
            "The high resolution of photos"
        );
        errors.Range(
            s.Browse.VideoHighResolutionPixels,
            1,
            MaxHighResolutionPixels,
            "browse.videoHighResolutionPixels",
            "The high resolution of videos"
        );
        errors.Range(s.Search.HistorySize, 0, MaxSearchHistory, "search.historySize", "Searches remembered");
    }

    private static void Scan(EditableSettings s, SettingErrors errors)
    {
        errors.Range(s.Scan.Parallelism, 1, 64, "scan.parallelism", "Folders scanned at once");
        errors.Check(
            s.Scan.IgnoredDirectories.All(IsName),
            "scan.ignoredDirectories",
            "Enter folder names, not paths."
        );
        errors.Check(s.Scan.IgnoredFiles.All(IsName), "scan.ignoredFiles", "Enter file names, not paths.");
        foreach (var kind in Enum.GetValues<ExclusionKind>())
        {
            var excluded = FolderExclusions
                .List(s, kind)
                .FirstOrDefault(f => LibraryPaths.NormalizeRelative(f) is null);
            errors.Check(
                excluded is null,
                FolderExclusions.Key(kind),
                $"“{excluded}” is not a folder of the library: enter paths relative to the library, like Movies/Old."
            );
        }

        static bool IsName(string name) => name.IndexOfAny(['/', '\\']) < 0;
    }

    private static void FileTypes(EditableSettings s, SettingErrors errors)
    {
        foreach (
            var (list, key) in new[]
            {
                (s.FileTypes.Images, "fileTypes.images"),
                (s.FileTypes.Videos, "fileTypes.videos"),
                (s.FileTypes.Audio, "fileTypes.audio"),
                (s.FileTypes.Text, "fileTypes.text"),
            }
        )
        {
            errors.Check(
                list.All(e => e.All(c => char.IsLetterOrDigit(c) || c is '_' or '-')),
                key,
                "Extensions can only contain letters, digits, “-” and “_”."
            );
        }

        var shared = s
            .FileTypes.Images.Intersect(s.FileTypes.Videos)
            .Concat(s.FileTypes.Images.Intersect(s.FileTypes.Audio))
            .Concat(s.FileTypes.Videos.Intersect(s.FileTypes.Audio))
            .FirstOrDefault();
        errors.Check(
            shared is null,
            "fileTypes",
            $"“{shared}” is in two lists: an extension can only be one kind of media."
        );
        var media = s.FileTypes.Text.FirstOrDefault(e =>
            s.FileTypes.Images.Contains(e) || s.FileTypes.Videos.Contains(e) || s.FileTypes.Audio.Contains(e)
        );
        errors.Check(
            media is null,
            "fileTypes.text",
            $"“{media}” is a kind of media: take it out of its media list first to show it as text."
        );
    }

    private static void FileTracking(EditableSettings s, SettingErrors errors)
    {
        errors.Range(
            s.FileTracking.Duplicates.MinimumKilobytes,
            0,
            MaxLargeImageKilobytes,
            "fileTracking.duplicates.minimumKilobytes",
            "The smallest size"
        );
        errors.Range(
            s.FileTracking.Duplicates.GroupsPerPage,
            1,
            Core.FileTracking.DuplicateFinder.MaxGroupsPerPage,
            "fileTracking.duplicates.groupsPerPage",
            "Groups per page"
        );
        errors.Range(
            s.FileTracking.Relink.RetentionDays,
            0,
            MaxRetentionDays,
            "fileTracking.relink.retentionDays",
            "The days missing files are kept"
        );
        errors.Range(
            s.FileTracking.SimilarVideos.MinimumPercent,
            Core.FileTracking.SimilarVideoFinder.LowestMinimumPercent,
            100,
            "fileTracking.similarVideos.minimumPercent",
            "The match"
        );
        errors.Range(
            s.FileTracking.SimilarPictures.MinimumPercent,
            Core.FileTracking.SimilarPictureFinder.LowestMinimumPercent,
            100,
            "fileTracking.similarPictures.minimumPercent",
            "The likeness of similar pictures"
        );
    }

    /// <summary>The days task logs and log entries are kept, and the picture editor's saves.</summary>
    private static void Records(EditableSettings s, SettingErrors errors)
    {
        errors.Range(
            s.Tasks.LogRetentionDays,
            0,
            MaxRetentionDays,
            "tasks.logRetentionDays",
            "The days task logs are kept"
        );
        errors.Range(s.Logs.RetentionDays, 0, MaxRetentionDays, "logs.retentionDays", "The days log entries are kept");
        errors.Check(
            s.Editor.OutputFolder is null || LibraryPaths.NormalizeRelative(s.Editor.OutputFolder) is not null,
            "editor.outputFolder",
            $"“{s.Editor.OutputFolder}” is not a folder of the library: enter a path relative to the library, "
                + $"like Edited or Photos/Edited, or leave it empty."
        );
        errors.Check(
            s.Editor.OutputFolder is null || s.Editor.OutputFolder.Length <= MaxEditorFolderLength,
            "editor.outputFolder",
            $"The folder can be at most {MaxEditorFolderLength} characters."
        );
        errors.Range(s.Editor.Quality, Editing.EditedImages.MinQuality, 100, "editor.quality", "The quality");
    }

    private static void Files(EditableSettings s, SettingErrors errors)
    {
        errors.Range(
            s.Files.Trash.RetentionDays,
            0,
            MaxRetentionDays,
            "files.trash.retentionDays",
            "The days in the trash"
        );
        errors.Range(
            s.Files.Activity.RetentionDays,
            0,
            MaxRetentionDays,
            "files.activity.retentionDays",
            "The days the activity is kept"
        );
        errors.Range(
            s.Files.MinimumFreeSpaceMegabytes,
            0,
            1_048_576,
            "files.minimumFreeSpaceMegabytes",
            "The free space kept"
        );
        errors.Range(
            s.Files.Uploads.MaxFileSizeMegabytes,
            0,
            1_073_741_823,
            "files.uploads.maxFileSizeMegabytes",
            "The largest upload"
        );
        errors.Range(
            s.Files.Uploads.KeepUnfinishedHours,
            1,
            8760,
            "files.uploads.keepUnfinishedHours",
            "The hours unfinished uploads are kept"
        );
        errors.Range(s.Files.MaxArchiveMegabytes, 0, 1_073_741_823, "files.maxArchiveMegabytes", "The largest zip");
        errors.Range(
            s.WebDav.LockMinutes,
            1,
            WebDavOptions.MaxLockMinutes,
            "webDav.lockMinutes",
            "The minutes a lock lasts"
        );
    }

    private static void KeepAlive(EditableSettings s, SettingErrors errors)
    {
        errors.Check(
            Enum.IsDefined(s.KeepAlive.Mode),
            "keepAlive.mode",
            "Choose which folders are kept alive from the list."
        );
        errors.Range(
            s.KeepAlive.IntervalSeconds,
            KeepAliveOptions.MinIntervalSeconds,
            KeepAliveOptions.MaxIntervalSeconds,
            "keepAlive.intervalSeconds",
            "The time between pings"
        );
        errors.Range(
            s.KeepAlive.TimeoutSeconds,
            KeepAliveOptions.MinTimeoutSeconds,
            KeepAliveOptions.MaxTimeoutSeconds,
            "keepAlive.timeoutSeconds",
            "The time limit"
        );
        errors.Check(
            Enum.IsDefined(s.KeepAlive.Method),
            "keepAlive.method",
            "Choose how the library folder is pinged from the list."
        );
        var notKept = s.KeepAlive.Folders.FirstOrDefault(f =>
            LibraryPaths.NormalizeRelative(f) is not { Length: > 0 } path || LibraryPaths.IsWorkFolderRelative(path)
        );
        errors.Check(
            notKept is null,
            "keepAlive.folders",
            $"“{notKept}” is not a folder of the library: enter paths relative to the library, like NAS/Photos."
        );
    }
}
