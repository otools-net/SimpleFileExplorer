using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>
/// The part of <see cref="SfeOptions"/> that can be changed from the web client, by level
/// (<see cref="SettingCatalog"/>). Left out on purpose: the library root, the thumbnail cache folder, the database, the
/// ffmpeg executable and the system commands. Those run programs or decide where data lives: only whoever runs the
/// server sets them, in the configuration files.
/// </summary>
public sealed class EditableSettings
{
    /// <inheritdoc cref="SfeOptions.DataServer"/>
    public string? DataServer { get; set; }

    /// <inheritdoc cref="SfeOptions.ShowHiddenItems"/>
    public bool ShowHiddenItems { get; set; }

    /// <inheritdoc cref="SfeOptions.OpenBrowser"/>
    public bool OpenBrowser { get; set; } = true;

    /// <inheritdoc cref="SfeOptions.FastSignIn"/>
    public bool FastSignIn { get; set; }

    /// <inheritdoc cref="SfeOptions.PublicAddress"/>
    public string? PublicAddress { get; set; }

    public BrowseSettings Browse { get; set; } = new();
    public SearchSettings Search { get; set; } = new();
    public ScanSettings Scan { get; set; } = new();
    public FileTypeSettings FileTypes { get; set; } = new();
    public ThumbnailSettings Thumbnails { get; set; } = new();
    public TrickplaySettings Trickplay { get; set; } = new();
    public TagSettings Tags { get; set; } = new();
    public PlayerSettings Player { get; set; } = new();
    public StreamingSettings Streaming { get; set; } = new();
    public FileTrackingSettings FileTracking { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();
    public ReadingOptions Reading { get; set; } = new();
    public TaskSettings Tasks { get; set; } = new();
    public LogSettings Logs { get; set; } = new();
    public EditorSettings Editor { get; set; } = new();
    public FileSettings Files { get; set; } = new();
    public KeepAliveSettings KeepAlive { get; set; } = new();
    public ConnectionSettings Connections { get; set; } = new();
    public SecuritySettings Security { get; set; } = new();
    public MailSettings Mail { get; set; } = new();

    public static EditableSettings From(SfeOptions options) =>
        new()
        {
            DataServer = options.DataServer,
            ShowHiddenItems = options.ShowHiddenItems,
            OpenBrowser = options.OpenBrowser,
            FastSignIn = options.FastSignIn,
            PublicAddress = options.PublicAddress,
            Browse = BrowseSettings.From(options.Browse),
            Search = SearchSettings.From(options.Search),
            Scan = ScanSettings.From(options.Scan),
            FileTypes = FileTypeSettings.From(options.FileTypes),
            Thumbnails = ThumbnailSettings.From(options.Thumbnails),
            Trickplay = TrickplaySettings.From(options.Trickplay),
            Tags = TagSettings.From(options.Tags),
            Player = PlayerSettings.From(options.Player),
            Streaming = StreamingSettings.From(options.Streaming),
            FileTracking = FileTrackingSettings.From(options.FileTracking),
            Appearance = AppearanceSettings.From(options.Appearance),
            Reading = options.Reading.Copy(),
            Tasks = TaskSettings.From(options.Tasks),
            Logs = LogSettings.From(options.Logs),
            Editor = EditorSettings.From(options.Editor),
            Files = FileSettings.From(options.Files),
            KeepAlive = KeepAliveSettings.From(options.KeepAlive),
            Connections = ConnectionSettings.From(options.Connections),
            Security = SecuritySettings.From(options.Security),
            Mail = MailSettings.From(options.Mail),
        };

    public void ApplyTo(SfeOptions options)
    {
        options.DataServer = DataServer;
        options.ShowHiddenItems = ShowHiddenItems;
        options.OpenBrowser = OpenBrowser;
        options.FastSignIn = FastSignIn;
        options.PublicAddress = PublicAddress;
        Browse.ApplyTo(options.Browse);
        Search.ApplyTo(options.Search);
        Scan.ApplyTo(options.Scan);
        FileTypes.ApplyTo(options.FileTypes);
        Thumbnails.ApplyTo(options.Thumbnails);
        Trickplay.ApplyTo(options.Trickplay);
        Tags.ApplyTo(options.Tags);
        Player.ApplyTo(options.Player);
        Streaming.ApplyTo(options.Streaming);
        FileTracking.ApplyTo(options.FileTracking);
        Appearance.ApplyTo(options.Appearance);
        options.Reading = Reading.Copy();
        Tasks.ApplyTo(options.Tasks);
        Logs.ApplyTo(options.Logs);
        Editor.ApplyTo(options.Editor);
        Files.ApplyTo(options.Files);
        KeepAlive.ApplyTo(options.KeepAlive);
        Connections.ApplyTo(options.Connections);
        Security.ApplyTo(options.Security);
        Mail.ApplyTo(options.Mail);
    }
}
