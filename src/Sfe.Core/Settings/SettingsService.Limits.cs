namespace Otools.Net.Sfe.Core.Settings;

/// <summary>The bounds <see cref="SettingsService"/> keeps settings within.</summary>
public sealed partial class SettingsService
{
    /// <summary>The largest page size a setting may name.</summary>
    public const int MaxPageSize = 10_000;

    /// <summary>Most searches a browser remembers (<c>Search:HistorySize</c>).</summary>
    public const int MaxSearchHistory = 100;

    /// <summary>Largest high resolution threshold, in pixels (a 16K picture is 15360×8640).</summary>
    public const int MaxHighResolutionPixels = 20000;

    /// <summary>1 GB: no photo is that large, so a bigger value is a typo.</summary>
    public const int MaxLargeImageKilobytes = 1_048_576;

    /// <summary>Ten years: longer is the same as keeping them until found (0).</summary>
    public const int MaxRetentionDays = 3650;

    /// <summary>Room for an Android intent link with a few extras.</summary>
    public const int MaxExternalUrlLength = 1000;

    /// <summary>A week: an external player's link is meant for watching now, not for sharing.</summary>
    public const int MaxLinkLifetimeMinutes = 10_080;

    /// <summary>Leaves room under SQL Server's 260 characters for the originals' folders and names.</summary>
    public const int MaxEditorFolderLength = 100;

    /// <summary>Longest name of a font of the reader's device (<c>reading.customFont</c>).</summary>
    public const int MaxCustomFontLength = 100;

    /// <summary>The longest dashboard layout (<c>browse.dashboard</c>): far more than every widget's id.</summary>
    public const int MaxDashboardLength = 1000;

    /// <summary>Videos converted at once (<c>Streaming:MaxStreams</c>).</summary>
    public const int MaxStreams = 32;

    /// <summary>
    /// Range of x264's constant rate factor (<c>Streaming:Quality</c>): beyond it, files grow for nothing or look bad.
    /// </summary>
    public const int MinStreamQuality = 15,
        MaxStreamQuality = 40;

    /// <summary>Range of <c>Streaming:MaxHeight</c> (besides 0, the video's own).</summary>
    public const int MinStreamHeight = 144,
        MaxStreamHeight = 4320;
}
