using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

public sealed class FileTrackingSettings
{
    public DuplicateSettings Duplicates { get; set; } = new();
    public RelinkSettings Relink { get; set; } = new();
    public SimilarVideoSettings SimilarVideos { get; set; } = new();

    public static FileTrackingSettings From(FileTrackingOptions options) =>
        new()
        {
            Duplicates = new()
            {
                MinimumKilobytes = options.Duplicates.MinimumKilobytes,
                GroupsPerPage = options.Duplicates.GroupsPerPage,
                AllowRemove = options.Duplicates.AllowRemove,
            },
            Relink = new()
            {
                Enabled = options.Relink.Enabled,
                MatchByName = options.Relink.MatchByName,
                RetentionDays = options.Relink.RetentionDays,
            },
            SimilarVideos = new() { MinimumPercent = options.SimilarVideos.MinimumPercent },
        };

    public void ApplyTo(FileTrackingOptions options)
    {
        options.Duplicates.MinimumKilobytes = Duplicates.MinimumKilobytes;
        options.Duplicates.GroupsPerPage = Duplicates.GroupsPerPage;
        options.Duplicates.AllowRemove = Duplicates.AllowRemove;
        options.Relink.Enabled = Relink.Enabled;
        options.Relink.MatchByName = Relink.MatchByName;
        options.Relink.RetentionDays = Relink.RetentionDays;
        options.SimilarVideos.MinimumPercent = SimilarVideos.MinimumPercent;
    }
}

public sealed class DuplicateSettings
{
    public int MinimumKilobytes { get; set; }
    public int GroupsPerPage { get; set; }
    public bool AllowRemove { get; set; }
}

public sealed class SimilarVideoSettings
{
    public int MinimumPercent { get; set; }
}

public sealed class RelinkSettings
{
    public bool Enabled { get; set; }
    public bool MatchByName { get; set; }
    public int RetentionDays { get; set; }
}

public sealed class FileSettings
{
    public bool PortableNames { get; set; }
    public WorkFolderLocation WorkFolder { get; set; }
    public bool DeletePermanently { get; set; }
    public TrashSettings Trash { get; set; } = new();
    public int MinimumFreeSpaceMegabytes { get; set; }
    public UploadSettings Uploads { get; set; } = new();
    public int MaxArchiveMegabytes { get; set; }

    public static FileSettings From(FileManagementOptions options) =>
        new()
        {
            PortableNames = options.PortableNames,
            WorkFolder = options.WorkFolder,
            DeletePermanently = options.DeletePermanently,
            Trash = new() { RetentionDays = options.Trash.RetentionDays },
            MinimumFreeSpaceMegabytes = options.MinimumFreeSpaceMegabytes,
            Uploads = new()
            {
                MaxFileSizeMegabytes = options.Uploads.MaxFileSizeMegabytes,
                KeepUnfinishedHours = options.Uploads.KeepUnfinishedHours,
            },
            MaxArchiveMegabytes = options.MaxArchiveMegabytes,
        };

    public void ApplyTo(FileManagementOptions options)
    {
        options.PortableNames = PortableNames;
        options.WorkFolder = WorkFolder;
        options.DeletePermanently = DeletePermanently;
        options.Trash.RetentionDays = Trash.RetentionDays;
        options.MinimumFreeSpaceMegabytes = MinimumFreeSpaceMegabytes;
        options.Uploads.MaxFileSizeMegabytes = Uploads.MaxFileSizeMegabytes;
        options.Uploads.KeepUnfinishedHours = Uploads.KeepUnfinishedHours;
        options.MaxArchiveMegabytes = MaxArchiveMegabytes;
    }
}

public sealed class UploadSettings
{
    public int MaxFileSizeMegabytes { get; set; }
    public int KeepUnfinishedHours { get; set; }
}

public sealed class TrashSettings
{
    public int RetentionDays { get; set; }
}

public sealed class KeepAliveSettings
{
    public KeepAliveMode Mode { get; set; }
    public int IntervalSeconds { get; set; }
    public int TimeoutSeconds { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> Folders { get; set; } = [];
    public KeepAliveMethod Method { get; set; }

    public static KeepAliveSettings From(KeepAliveOptions options) =>
        new()
        {
            Mode = options.Mode,
            IntervalSeconds = options.IntervalSeconds,
            TimeoutSeconds = options.TimeoutSeconds,
            Folders = [.. options.Folders],
            Method = options.Method,
        };

    public void ApplyTo(KeepAliveOptions options)
    {
        options.Mode = Mode;
        options.IntervalSeconds = IntervalSeconds;
        options.TimeoutSeconds = TimeoutSeconds;
        options.Folders = [.. Folders];
        options.Method = Method;
    }
}
