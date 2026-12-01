using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

public class PageSettings
{
    public int DefaultPageSize { get; set; }
    public int MaxPageSize { get; set; }
}

public sealed class BrowseSettings : PageSettings
{
    public int FolderPictures { get; set; }
    public bool CopyPaths { get; set; }
    public bool LiveChanges { get; set; }
    public StartPage StartPage { get; set; }
    public string Dashboard { get; set; } = string.Empty;
    public bool ShowResolution { get; set; }
    public bool ShowDuration { get; set; }
    public bool ResolutionMark { get; set; }
    public int ImageHighResolutionPixels { get; set; }
    public int VideoHighResolutionPixels { get; set; }

    public static BrowseSettings From(BrowseOptions options) =>
        new()
        {
            DefaultPageSize = options.DefaultPageSize,
            MaxPageSize = options.MaxPageSize,
            FolderPictures = options.FolderPictures,
            CopyPaths = options.CopyPaths,
            LiveChanges = options.LiveChanges,
            StartPage = options.StartPage,
            Dashboard = options.Dashboard,
            ShowResolution = options.ShowResolution,
            ShowDuration = options.ShowDuration,
            ResolutionMark = options.ResolutionMark,
            ImageHighResolutionPixels = options.ImageHighResolutionPixels,
            VideoHighResolutionPixels = options.VideoHighResolutionPixels,
        };

    public void ApplyTo(BrowseOptions options)
    {
        options.DefaultPageSize = DefaultPageSize;
        options.MaxPageSize = MaxPageSize;
        options.FolderPictures = FolderPictures;
        options.CopyPaths = CopyPaths;
        options.LiveChanges = LiveChanges;
        options.StartPage = StartPage;
        options.Dashboard = Dashboard;
        options.ShowResolution = ShowResolution;
        options.ShowDuration = ShowDuration;
        options.ResolutionMark = ResolutionMark;
        options.ImageHighResolutionPixels = ImageHighResolutionPixels;
        options.VideoHighResolutionPixels = VideoHighResolutionPixels;
    }
}

public sealed class SearchSettings : PageSettings
{
    public bool Explain { get; set; }
    public int HistorySize { get; set; }

    public static SearchSettings From(SearchOptions options) =>
        new()
        {
            DefaultPageSize = options.DefaultPageSize,
            MaxPageSize = options.MaxPageSize,
            Explain = options.Explain,
            HistorySize = options.HistorySize,
        };

    public void ApplyTo(SearchOptions options)
    {
        options.DefaultPageSize = DefaultPageSize;
        options.MaxPageSize = MaxPageSize;
        options.Explain = Explain;
        options.HistorySize = HistorySize;
    }
}

public sealed class ScanSettings
{
    public List<string> IgnoredDirectories { get; set; } = [];
    public List<string> IgnoredFiles { get; set; } = [];

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];
    public int Parallelism { get; set; }
    public bool ComputeHashes { get; set; }
    public bool ReadResolution { get; set; }
    public bool IndexWhenListed { get; set; }

    public static ScanSettings From(ScanOptions options) =>
        new()
        {
            IgnoredDirectories = [.. options.IgnoredDirectories],
            IgnoredFiles = [.. options.IgnoredFiles],
            ExcludedFolders = [.. options.ExcludedFolders],
            Parallelism = options.Parallelism,
            ComputeHashes = options.ComputeHashes,
            ReadResolution = options.ReadResolution,
            IndexWhenListed = options.IndexWhenListed,
        };

    public void ApplyTo(ScanOptions options)
    {
        options.IgnoredDirectories = [.. IgnoredDirectories];
        options.IgnoredFiles = [.. IgnoredFiles];
        options.ExcludedFolders = [.. ExcludedFolders];
        options.Parallelism = Parallelism;
        options.ComputeHashes = ComputeHashes;
        options.ReadResolution = ReadResolution;
        options.IndexWhenListed = IndexWhenListed;
    }
}

public sealed class FileTypeSettings
{
    public List<string> Images { get; set; } = [];
    public List<string> Videos { get; set; } = [];
    public List<string> Audio { get; set; } = [];
    public List<string> Text { get; set; } = [];

    public static FileTypeSettings From(FileTypeOptions options) =>
        new()
        {
            Images = [.. options.Images],
            Videos = [.. options.Videos],
            Audio = [.. options.Audio],
            Text = [.. options.Text],
        };

    public void ApplyTo(FileTypeOptions options)
    {
        options.Images = [.. Images];
        options.Videos = [.. Videos];
        options.Audio = [.. Audio];
        options.Text = [.. Text];
    }
}

public sealed class AppearanceSettings
{
    public Theme Theme { get; set; }

    public static AppearanceSettings From(AppearanceOptions options) => new() { Theme = options.Theme };

    public void ApplyTo(AppearanceOptions options) => options.Theme = Theme;
}

/// <param name="Values">Settings in effect at <paramref name="Level"/>.</param>
/// <param name="Customized">The level has values of its own (for the server: the settings file), rather than all
/// inherited.</param>
/// <param name="Level">The level the values are read at.</param>
/// <param name="Keys">For each setting, where its value comes from and whether the level may change or lock it; null
/// without levels.</param>
public sealed record SettingsView(
    EditableSettings Values,
    bool Customized,
    SettingLevel Level = SettingLevel.Server,
    IReadOnlyDictionary<string, SettingState>? Keys = null
);

public sealed class TaskSettings
{
    public int LogRetentionDays { get; set; }

    public static TaskSettings From(TaskOptions options) => new() { LogRetentionDays = options.LogRetentionDays };

    public void ApplyTo(TaskOptions options) => options.LogRetentionDays = LogRetentionDays;
}

/// <summary>
/// The server's log; its folder (<see cref="LogOptions.Directory"/>) is only set in the configuration.
/// </summary>
public sealed class LogSettings
{
    public int RetentionDays { get; set; }
    public bool WriteFiles { get; set; }

    public static LogSettings From(LogOptions options) =>
        new() { RetentionDays = options.RetentionDays, WriteFiles = options.WriteFiles };

    public void ApplyTo(LogOptions options)
    {
        options.RetentionDays = RetentionDays;
        options.WriteFiles = WriteFiles;
    }
}

public sealed class EditorSettings
{
    /// <summary>
    /// A library folder, relative to the root and separated by <c>/</c>; empty = next to the originals.
    /// </summary>
    public string? OutputFolder { get; set; }
    public int Quality { get; set; }

    public static EditorSettings From(EditorOptions options) =>
        new() { OutputFolder = options.OutputFolder, Quality = options.Quality };

    public void ApplyTo(EditorOptions options)
    {
        options.OutputFolder = OutputFolder;
        options.Quality = Quality;
    }
}
