using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

public sealed class ThumbnailSettings
{
    public bool Enabled { get; set; }
    public int VideoSeekSeconds { get; set; }
    public int Width { get; set; }
    public int LargeImageKilobytes { get; set; }
    public bool SingleViewOriginals { get; set; }
    public bool AnimatedHover { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];
    public int MaxConcurrency { get; set; }
    public int TimeoutSeconds { get; set; }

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

public sealed class TrickplaySettings
{
    public bool Enabled { get; set; }

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> Folders { get; set; } = [];

    /// <summary>Library folders, relative to the root and separated by <c>/</c>.</summary>
    public List<string> ExcludedFolders { get; set; } = [];
    public int IntervalSeconds { get; set; }
    public int Width { get; set; }
    public int Columns { get; set; }
    public int Rows { get; set; }
    public bool KeyFramesOnly { get; set; }
    public int Parallelism { get; set; }
    public int TimeoutMinutes { get; set; }
    public int RecheckHours { get; set; }
    public bool HoverPreview { get; set; }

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

public sealed class TagSettings
{
    public bool RecordHistory { get; set; }
    public int SidebarCount { get; set; }
    public bool SidebarPopular { get; set; }
    public bool SidebarSearched { get; set; }
    public bool SidebarLucky { get; set; }

    public static TagSettings From(TagOptions options) =>
        new()
        {
            RecordHistory = options.RecordHistory,
            SidebarCount = options.SidebarCount,
            SidebarPopular = options.SidebarPopular,
            SidebarSearched = options.SidebarSearched,
            SidebarLucky = options.SidebarLucky,
        };

    public void ApplyTo(TagOptions options)
    {
        options.RecordHistory = RecordHistory;
        options.SidebarCount = SidebarCount;
        options.SidebarPopular = SidebarPopular;
        options.SidebarSearched = SidebarSearched;
        options.SidebarLucky = SidebarLucky;
    }
}

public sealed class PlayerSettings
{
    public int SeekSeconds { get; set; }
    public bool Loop { get; set; }
    public string? ExternalName { get; set; }
    public string? ExternalUrl { get; set; }
    public int LinkLifetimeMinutes { get; set; }
    public bool Flash { get; set; }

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

public sealed class StreamingSettings
{
    public StreamingMode Mode { get; set; }
    public int MaxStreams { get; set; }
    public int Quality { get; set; }
    public int MaxHeight { get; set; }
    public bool CopyVideo { get; set; }

    public static StreamingSettings From(StreamingOptions options) =>
        new()
        {
            Mode = options.Mode,
            MaxStreams = options.MaxStreams,
            Quality = options.Quality,
            MaxHeight = options.MaxHeight,
            CopyVideo = options.CopyVideo,
        };

    public void ApplyTo(StreamingOptions options)
    {
        options.Mode = Mode;
        options.MaxStreams = MaxStreams;
        options.Quality = Quality;
        options.MaxHeight = MaxHeight;
        options.CopyVideo = CopyVideo;
    }
}
