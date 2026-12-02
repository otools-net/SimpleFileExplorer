using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Options.Viewing;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>The settings of thumbnails that the settings pages change (<see cref="ThumbnailOptions"/>).</summary>
public sealed class ThumbnailSettings
{
    /// <summary>Thumbnails are made and shown.</summary>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="ThumbnailOptions.VideoSeekSeconds"/>
    public int VideoSeekSeconds { get; set; }

    /// <inheritdoc cref="ThumbnailOptions.Width"/>
    public int Width { get; set; }

    /// <inheritdoc cref="ThumbnailOptions.LargeImageKilobytes"/>
    public int LargeImageKilobytes { get; set; }

    /// <inheritdoc cref="ThumbnailOptions.SingleViewOriginals"/>
    public bool SingleViewOriginals { get; set; }

    /// <inheritdoc cref="ThumbnailOptions.AnimatedHover"/>
    public bool AnimatedHover { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];

    /// <inheritdoc cref="ThumbnailOptions.MaxConcurrency"/>
    public int MaxConcurrency { get; set; }

    /// <summary>Seconds ffmpeg may take over one thumbnail before it is stopped.</summary>
    public int TimeoutSeconds { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static ThumbnailSettings From(ThumbnailOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            VideoSeekSeconds = options.VideoSeekSeconds,
            Width = options.Width,
            LargeImageKilobytes = options.LargeImageKilobytes,
            SingleViewOriginals = options.SingleViewOriginals,
            AnimatedHover = options.AnimatedHover,
            ExcludedFolders = [.. options.ExcludedFolders],
            MaxConcurrency = options.MaxConcurrency,
            TimeoutSeconds = options.TimeoutSeconds,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(ThumbnailOptions options)
    {
        options.Enabled = Enabled;
        options.VideoSeekSeconds = VideoSeekSeconds;
        options.Width = Width;
        options.LargeImageKilobytes = LargeImageKilobytes;
        options.SingleViewOriginals = SingleViewOriginals;
        options.AnimatedHover = AnimatedHover;
        options.ExcludedFolders = [.. ExcludedFolders];
        options.MaxConcurrency = MaxConcurrency;
        options.TimeoutSeconds = TimeoutSeconds;
    }
}

/// <summary>The settings of trickplay that the settings pages change (<see cref="TrickplayOptions"/>).</summary>
public sealed class TrickplaySettings
{
    /// <inheritdoc cref="TrickplayOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> Folders { get; set; } = [];

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];

    /// <inheritdoc cref="TrickplayOptions.IntervalSeconds"/>
    public int IntervalSeconds { get; set; }

    /// <inheritdoc cref="TrickplayOptions.Width"/>
    public int Width { get; set; }

    /// <inheritdoc cref="TrickplayOptions.Columns"/>
    public int Columns { get; set; }

    /// <inheritdoc cref="TrickplayOptions.Rows"/>
    public int Rows { get; set; }

    /// <inheritdoc cref="TrickplayOptions.KeyFramesOnly"/>
    public bool KeyFramesOnly { get; set; }

    /// <inheritdoc cref="TrickplayOptions.Parallelism"/>
    public int Parallelism { get; set; }

    /// <inheritdoc cref="TrickplayOptions.TimeoutMinutes"/>
    public int TimeoutMinutes { get; set; }

    /// <inheritdoc cref="TrickplayOptions.RecheckHours"/>
    public int RecheckHours { get; set; }

    /// <inheritdoc cref="TrickplayOptions.HoverPreview"/>
    public bool HoverPreview { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static TrickplaySettings From(TrickplayOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            Folders = [.. options.Folders],
            ExcludedFolders = [.. options.ExcludedFolders],
            IntervalSeconds = options.IntervalSeconds,
            Width = options.Width,
            Columns = options.Columns,
            Rows = options.Rows,
            KeyFramesOnly = options.KeyFramesOnly,
            Parallelism = options.Parallelism,
            TimeoutMinutes = options.TimeoutMinutes,
            RecheckHours = options.RecheckHours,
            HoverPreview = options.HoverPreview,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(TrickplayOptions options)
    {
        options.Enabled = Enabled;
        options.Folders = [.. Folders];
        options.ExcludedFolders = [.. ExcludedFolders];
        options.IntervalSeconds = IntervalSeconds;
        options.Width = Width;
        options.Columns = Columns;
        options.Rows = Rows;
        options.KeyFramesOnly = KeyFramesOnly;
        options.Parallelism = Parallelism;
        options.TimeoutMinutes = TimeoutMinutes;
        options.RecheckHours = RecheckHours;
        options.HoverPreview = HoverPreview;
    }
}

/// <summary>The settings of tags that the settings pages change (<see cref="TagOptions"/>).</summary>
public sealed class TagSettings
{
    /// <inheritdoc cref="TagOptions.RecordHistory"/>
    public bool RecordHistory { get; set; }

    /// <inheritdoc cref="TagOptions.SidebarCount"/>
    public int SidebarCount { get; set; }

    /// <inheritdoc cref="TagOptions.SidebarPopular"/>
    public bool SidebarPopular { get; set; }

    /// <inheritdoc cref="TagOptions.SidebarSearched"/>
    public bool SidebarSearched { get; set; }

    /// <inheritdoc cref="TagOptions.SidebarLucky"/>
    public bool SidebarLucky { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static TagSettings From(TagOptions options) =>
        new()
        {
            RecordHistory = options.RecordHistory,
            SidebarCount = options.SidebarCount,
            SidebarPopular = options.SidebarPopular,
            SidebarSearched = options.SidebarSearched,
            SidebarLucky = options.SidebarLucky,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(TagOptions options)
    {
        options.RecordHistory = RecordHistory;
        options.SidebarCount = SidebarCount;
        options.SidebarPopular = SidebarPopular;
        options.SidebarSearched = SidebarSearched;
        options.SidebarLucky = SidebarLucky;
    }
}

/// <summary>The settings of the player that the settings pages change (<see cref="PlayerOptions"/>).</summary>
public sealed class PlayerSettings
{
    /// <inheritdoc cref="PlayerOptions.SeekSeconds"/>
    public int SeekSeconds { get; set; }

    /// <inheritdoc cref="PlayerOptions.Loop"/>
    public bool Loop { get; set; }

    /// <inheritdoc cref="PlayerOptions.ExternalName"/>
    public string? ExternalName { get; set; }

    /// <inheritdoc cref="PlayerOptions.ExternalUrl"/>
    public string? ExternalUrl { get; set; }

    /// <inheritdoc cref="PlayerOptions.LinkLifetimeMinutes"/>
    public int LinkLifetimeMinutes { get; set; }

    /// <inheritdoc cref="PlayerOptions.Flash"/>
    public bool Flash { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static PlayerSettings From(PlayerOptions options) =>
        new()
        {
            SeekSeconds = options.SeekSeconds,
            Loop = options.Loop,
            ExternalName = options.ExternalName,
            ExternalUrl = options.ExternalUrl,
            LinkLifetimeMinutes = options.LinkLifetimeMinutes,
            Flash = options.Flash,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(PlayerOptions options)
    {
        options.SeekSeconds = SeekSeconds;
        options.Loop = Loop;
        options.ExternalName = ExternalName;
        options.ExternalUrl = ExternalUrl;
        options.LinkLifetimeMinutes = LinkLifetimeMinutes;
        options.Flash = Flash;
    }
}

/// <summary>The settings of video streaming that the settings pages change (<see cref="StreamingOptions"/>).</summary>
public sealed class StreamingSettings
{
    /// <inheritdoc cref="StreamingMode"/>
    public StreamingMode Mode { get; set; }

    /// <inheritdoc cref="StreamingOptions.MaxStreams"/>
    public int MaxStreams { get; set; }

    /// <inheritdoc cref="StreamingOptions.Quality"/>
    public int Quality { get; set; }

    /// <inheritdoc cref="StreamingOptions.MaxHeight"/>
    public int MaxHeight { get; set; }

    /// <inheritdoc cref="StreamingOptions.CopyVideo"/>
    public bool CopyVideo { get; set; }

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static StreamingSettings From(StreamingOptions options) =>
        new()
        {
            Mode = options.Mode,
            MaxStreams = options.MaxStreams,
            Quality = options.Quality,
            MaxHeight = options.MaxHeight,
            CopyVideo = options.CopyVideo,
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(StreamingOptions options)
    {
        options.Mode = Mode;
        options.MaxStreams = MaxStreams;
        options.Quality = Quality;
        options.MaxHeight = MaxHeight;
        options.CopyVideo = CopyVideo;
    }
}
