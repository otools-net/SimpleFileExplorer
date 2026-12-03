using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>The page sizes of a list the web client pages through (browse, search).</summary>
public class PageSettings
{
    /// <summary>Items on a page when the web client doesn't ask for another number.</summary>
    public int DefaultPageSize { get; set; }

    /// <summary>The most items a page may hold, whatever the web client asks.</summary>
    public int MaxPageSize { get; set; }
}

/// <summary>
/// The settings of browsing the library that the settings pages change (<see cref="BrowseOptions"/>).
/// </summary>
public sealed class BrowseSettings : PageSettings
{
    /// <inheritdoc cref="BrowseOptions.FolderPictures"/>
    public int FolderPictures { get; set; }

    /// <inheritdoc cref="BrowseOptions.CopyPaths"/>
    public bool CopyPaths { get; set; }

    /// <inheritdoc cref="BrowseOptions.LiveChanges"/>
    public bool LiveChanges { get; set; }

    /// <inheritdoc cref="BrowseOptions.StartPage"/>
    public StartPage StartPage { get; set; }

    /// <inheritdoc cref="BrowseOptions.Dashboard"/>
    public string Dashboard { get; set; } = string.Empty;

    /// <inheritdoc cref="BrowseOptions.ShowResolution"/>
    public bool ShowResolution { get; set; }

    /// <inheritdoc cref="BrowseOptions.ShowDuration"/>
    public bool ShowDuration { get; set; }

    /// <inheritdoc cref="BrowseOptions.ResolutionMark"/>
    public bool ResolutionMark { get; set; }

    /// <inheritdoc cref="BrowseOptions.ImageHighResolutionPixels"/>
    public int ImageHighResolutionPixels { get; set; }

    /// <inheritdoc cref="BrowseOptions.VideoHighResolutionPixels"/>
    public int VideoHighResolutionPixels { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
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

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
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

/// <summary>The settings of search that the settings pages change (<see cref="SearchOptions"/>).</summary>
public sealed class SearchSettings : PageSettings
{
    /// <inheritdoc cref="SearchOptions.Explain"/>
    public bool Explain { get; set; }

    /// <inheritdoc cref="SearchOptions.HistorySize"/>
    public int HistorySize { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static SearchSettings From(SearchOptions options) =>
        new()
        {
            DefaultPageSize = options.DefaultPageSize,
            MaxPageSize = options.MaxPageSize,
            Explain = options.Explain,
            HistorySize = options.HistorySize,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(SearchOptions options)
    {
        options.DefaultPageSize = DefaultPageSize;
        options.MaxPageSize = MaxPageSize;
        options.Explain = Explain;
        options.HistorySize = HistorySize;
    }
}

/// <summary>The settings of scans that the settings pages change (<see cref="ScanOptions"/>).</summary>
public sealed class ScanSettings
{
    /// <inheritdoc cref="ScanOptions.IgnoredDirectories"/>
    public List<string> IgnoredDirectories { get; set; } = [];

    /// <inheritdoc cref="ScanOptions.IgnoredFiles"/>
    public List<string> IgnoredFiles { get; set; } = [];

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];

    /// <inheritdoc cref="ScanOptions.Parallelism"/>
    public int Parallelism { get; set; }

    /// <inheritdoc cref="ScanOptions.ComputeHashes"/>
    public bool ComputeHashes { get; set; }

    /// <inheritdoc cref="ScanOptions.ReadResolution"/>
    public bool ReadResolution { get; set; }

    /// <inheritdoc cref="ScanOptions.IndexWhenListed"/>
    public bool IndexWhenListed { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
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

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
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

/// <summary>The settings of file types that the settings pages change (<see cref="FileTypeOptions"/>).</summary>
public sealed class FileTypeSettings
{
    /// <summary>The extensions (without the dot) of the files shown as images.</summary>
    public List<string> Images { get; set; } = [];

    /// <summary>The extensions (without the dot) of the files played as videos.</summary>
    public List<string> Videos { get; set; } = [];

    /// <summary>The extensions (without the dot) of the files played as audio.</summary>
    public List<string> Audio { get; set; } = [];

    /// <inheritdoc cref="FileTypeOptions.Text"/>
    public List<string> Text { get; set; } = [];

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static FileTypeSettings From(FileTypeOptions options) =>
        new()
        {
            Images = [.. options.Images],
            Videos = [.. options.Videos],
            Audio = [.. options.Audio],
            Text = [.. options.Text],
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(FileTypeOptions options)
    {
        options.Images = [.. Images];
        options.Videos = [.. Videos];
        options.Audio = [.. Audio];
        options.Text = [.. Text];
    }
}

/// <summary>The settings of the app's look that the settings pages change (<see cref="AppearanceOptions"/>).</summary>
public sealed class AppearanceSettings
{
    /// <inheritdoc cref="AppearanceOptions.Theme"/>
    public Theme Theme { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static AppearanceSettings From(AppearanceOptions options) => new() { Theme = options.Theme };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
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

/// <summary>The settings of background tasks that the settings pages change (<see cref="TaskOptions"/>).</summary>
public sealed class TaskSettings
{
    /// <inheritdoc cref="TaskOptions.LogRetentionDays"/>
    public int LogRetentionDays { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static TaskSettings From(TaskOptions options) => new() { LogRetentionDays = options.LogRetentionDays };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(TaskOptions options) => options.LogRetentionDays = LogRetentionDays;
}

/// <summary>
/// The server's log; its folder (<see cref="LogOptions.Directory"/>) is only set in the configuration.
/// </summary>
public sealed class LogSettings
{
    /// <inheritdoc cref="LogOptions.RetentionDays"/>
    public int RetentionDays { get; set; }

    /// <inheritdoc cref="LogOptions.WriteFiles"/>
    public bool WriteFiles { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static LogSettings From(LogOptions options) =>
        new() { RetentionDays = options.RetentionDays, WriteFiles = options.WriteFiles };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(LogOptions options)
    {
        options.RetentionDays = RetentionDays;
        options.WriteFiles = WriteFiles;
    }
}

/// <summary>The settings of the picture editor that the settings pages change (<see cref="EditorOptions"/>).</summary>
public sealed class EditorSettings
{
    /// <summary>
    /// A library folder, relative to the root and separated by <c>/</c>; empty = next to the originals.
    /// </summary>
    public string? OutputFolder { get; set; }

    /// <inheritdoc cref="EditorOptions.Quality"/>
    public int Quality { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static EditorSettings From(EditorOptions options) =>
        new() { OutputFolder = options.OutputFolder, Quality = options.Quality };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(EditorOptions options)
    {
        options.OutputFolder = OutputFolder;
        options.Quality = Quality;
    }
}
