using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>The settings of file tracking that the settings pages change (<see cref="FileTrackingOptions"/>).</summary>
public sealed class FileTrackingSettings
{
    /// <inheritdoc cref="DuplicateOptions"/>
    public DuplicateSettings Duplicates { get; set; } = new();

    /// <inheritdoc cref="RelinkOptions"/>
    public RelinkSettings Relink { get; set; } = new();

    /// <inheritdoc cref="SimilarVideoOptions"/>
    public SimilarVideoSettings SimilarVideos { get; set; } = new();

    /// <inheritdoc cref="SimilarPictureOptions"/>
    public SimilarPictureSettings SimilarPictures { get; set; } = new();

    /// <summary>The values of <paramref name="options"/>.</summary>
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
            SimilarPictures = new() { MinimumPercent = options.SimilarPictures.MinimumPercent },
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(FileTrackingOptions options)
    {
        options.Duplicates.MinimumKilobytes = Duplicates.MinimumKilobytes;
        options.Duplicates.GroupsPerPage = Duplicates.GroupsPerPage;
        options.Duplicates.AllowRemove = Duplicates.AllowRemove;
        options.Relink.Enabled = Relink.Enabled;
        options.Relink.MatchByName = Relink.MatchByName;
        options.Relink.RetentionDays = Relink.RetentionDays;
        options.SimilarVideos.MinimumPercent = SimilarVideos.MinimumPercent;
        options.SimilarPictures.MinimumPercent = SimilarPictures.MinimumPercent;
    }
}

/// <summary>The settings of duplicate files that the settings pages change (<see cref="DuplicateOptions"/>).</summary>
public sealed class DuplicateSettings
{
    /// <inheritdoc cref="DuplicateOptions.MinimumKilobytes"/>
    public int MinimumKilobytes { get; set; }

    /// <inheritdoc cref="DuplicateOptions.GroupsPerPage"/>
    public int GroupsPerPage { get; set; }

    /// <inheritdoc cref="DuplicateOptions.AllowRemove"/>
    public bool AllowRemove { get; set; }
}

/// <summary>
/// The settings of similar videos that the settings pages change (<see cref="SimilarVideoOptions"/>).
/// </summary>
public sealed class SimilarVideoSettings
{
    /// <inheritdoc cref="SimilarVideoOptions.MinimumPercent"/>
    public int MinimumPercent { get; set; }
}

/// <summary>
/// The settings of similar pictures that the settings pages change (<see cref="SimilarPictureOptions"/>).
/// </summary>
public sealed class SimilarPictureSettings
{
    /// <inheritdoc cref="SimilarPictureOptions.MinimumPercent"/>
    /// <remarks>The default when a client sends none (one written before similar pictures).</remarks>
    public int MinimumPercent { get; set; } = SimilarPictureOptions.DefaultMinimumPercent;
}

/// <summary>
/// The settings of missing files found again that the settings pages change (<see cref="RelinkOptions"/>).
/// </summary>
public sealed class RelinkSettings
{
    /// <inheritdoc cref="RelinkOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="RelinkOptions.MatchByName"/>
    public bool MatchByName { get; set; }

    /// <inheritdoc cref="RelinkOptions.RetentionDays"/>
    public int RetentionDays { get; set; }
}

/// <summary>
/// The settings of file operations that the settings pages change (<see cref="FileManagementOptions"/>).
/// </summary>
public sealed class FileSettings
{
    /// <inheritdoc cref="FileManagementOptions.PortableNames"/>
    public bool PortableNames { get; set; }

    /// <inheritdoc cref="FileManagementOptions.WorkFolder"/>
    public WorkFolderLocation WorkFolder { get; set; }

    /// <inheritdoc cref="FileManagementOptions.DeletePermanently"/>
    public bool DeletePermanently { get; set; }

    /// <summary>How long the trash keeps what was deleted.</summary>
    public TrashSettings Trash { get; set; } = new();

    /// <summary>Whether the space keeps its activity, and for how long.</summary>
    public ActivitySettings Activity { get; set; } = new();

    /// <inheritdoc cref="FileManagementOptions.MinimumFreeSpaceMegabytes"/>
    public int MinimumFreeSpaceMegabytes { get; set; }

    /// <summary>The limits of uploads: their size, and how long an unfinished one is kept.</summary>
    public UploadSettings Uploads { get; set; } = new();

    /// <inheritdoc cref="FileManagementOptions.MaxArchiveMegabytes"/>
    public int MaxArchiveMegabytes { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static FileSettings From(FileManagementOptions options) =>
        new()
        {
            PortableNames = options.PortableNames,
            WorkFolder = options.WorkFolder,
            DeletePermanently = options.DeletePermanently,
            Trash = new() { RetentionDays = options.Trash.RetentionDays },
            Activity = new() { Enabled = options.Activity.Enabled, RetentionDays = options.Activity.RetentionDays },
            MinimumFreeSpaceMegabytes = options.MinimumFreeSpaceMegabytes,
            Uploads = new()
            {
                MaxFileSizeMegabytes = options.Uploads.MaxFileSizeMegabytes,
                KeepUnfinishedHours = options.Uploads.KeepUnfinishedHours,
            },
            MaxArchiveMegabytes = options.MaxArchiveMegabytes,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(FileManagementOptions options)
    {
        options.PortableNames = PortableNames;
        options.WorkFolder = WorkFolder;
        options.DeletePermanently = DeletePermanently;
        options.Trash.RetentionDays = Trash.RetentionDays;
        options.Activity.Enabled = Activity.Enabled;
        options.Activity.RetentionDays = Activity.RetentionDays;
        options.MinimumFreeSpaceMegabytes = MinimumFreeSpaceMegabytes;
        options.Uploads.MaxFileSizeMegabytes = Uploads.MaxFileSizeMegabytes;
        options.Uploads.KeepUnfinishedHours = Uploads.KeepUnfinishedHours;
        options.MaxArchiveMegabytes = MaxArchiveMegabytes;
    }
}

/// <summary>The settings of uploads that the settings pages change (<see cref="UploadOptions"/>).</summary>
public sealed class UploadSettings
{
    /// <inheritdoc cref="UploadOptions.MaxFileSizeMegabytes"/>
    public int MaxFileSizeMegabytes { get; set; }

    /// <inheritdoc cref="UploadOptions.KeepUnfinishedHours"/>
    public int KeepUnfinishedHours { get; set; }
}

/// <summary>The settings of the trash that the settings pages change (<see cref="TrashOptions"/>).</summary>
public sealed class TrashSettings
{
    /// <inheritdoc cref="TrashOptions.RetentionDays"/>
    public int RetentionDays { get; set; }
}

/// <summary>The settings of the activity that the settings pages change (<see cref="ActivityOptions"/>).</summary>
public sealed class ActivitySettings
{
    /// <inheritdoc cref="ActivityOptions.Enabled"/>
    public bool Enabled { get; set; } = true;

    /// <inheritdoc cref="ActivityOptions.RetentionDays"/>
    public int RetentionDays { get; set; } = 90;
}

/// <summary>
/// The settings of keeping network folders awake that the settings pages change (<see cref="KeepAliveOptions"/>).
/// </summary>
public sealed class KeepAliveSettings
{
    /// <inheritdoc cref="KeepAliveOptions.Mode"/>
    public KeepAliveMode Mode { get; set; }

    /// <inheritdoc cref="KeepAliveOptions.IntervalSeconds"/>
    public int IntervalSeconds { get; set; }

    /// <inheritdoc cref="KeepAliveOptions.TimeoutSeconds"/>
    public int TimeoutSeconds { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> Folders { get; set; } = [];

    /// <inheritdoc cref="KeepAliveOptions.Method"/>
    public KeepAliveMethod Method { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static KeepAliveSettings From(KeepAliveOptions options) =>
        new()
        {
            Mode = options.Mode,
            IntervalSeconds = options.IntervalSeconds,
            TimeoutSeconds = options.TimeoutSeconds,
            Folders = [.. options.Folders],
            Method = options.Method,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(KeepAliveOptions options)
    {
        options.Mode = Mode;
        options.IntervalSeconds = IntervalSeconds;
        options.TimeoutSeconds = TimeoutSeconds;
        options.Folders = [.. Folders];
        options.Method = Method;
    }
}
