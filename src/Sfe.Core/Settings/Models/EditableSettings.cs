using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;

namespace Otools.Net.Sfe.Core.Settings.Models;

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

    /// <summary>Browsing the library: page sizes, folder cards, the start page, what cards show.</summary>
    public BrowseSettings Browse { get; set; } = new();

    /// <summary>Search: page sizes, the explanation of a search, the history kept.</summary>
    public SearchSettings Search { get; set; } = new();

    /// <summary>Scans: what they leave out, how many folders at once, fingerprints, resolutions.</summary>
    public ScanSettings Scan { get; set; } = new();

    /// <summary>Which extensions are images, videos, audio and text.</summary>
    public FileTypeSettings FileTypes { get; set; } = new();

    /// <summary>Thumbnails: whether they are made, their size, the folders left out, how many at once.</summary>
    public ThumbnailSettings Thumbnails { get; set; } = new();

    /// <summary>Trickplay: the pictures of a video's timeline, and which folders get them.</summary>
    public TrickplaySettings Trickplay { get; set; } = new();

    /// <summary>Tags: their history and what the sidebar shows.</summary>
    public TagSettings Tags { get; set; } = new();

    /// <summary>The player: seeking, looping, the external player and Flash.</summary>
    public PlayerSettings Player { get; set; } = new();

    /// <summary>Video streaming through ffmpeg: when, how many at once, at what quality.</summary>
    public StreamingSettings Streaming { get; set; } = new();

    /// <summary>Duplicates, similar videos and missing files found again.</summary>
    public FileTrackingSettings FileTracking { get; set; } = new();

    /// <summary>The app's look: its theme.</summary>
    public AppearanceSettings Appearance { get; set; } = new();

    /// <summary>How the server presents itself: its name and accent colour.</summary>
    public BrandingSettings Branding { get; set; } = new();

    /// <inheritdoc cref="ReadingOptions"/>
    public ReadingOptions Reading { get; set; } = new();

    /// <summary>The background tasks: how long their runs are kept.</summary>
    public TaskSettings Tasks { get; set; } = new();

    /// <summary>The logs: how long they are kept, and whether they go to files too.</summary>
    public LogSettings Logs { get; set; } = new();

    /// <summary>The picture editor: the quality of the pictures it saves.</summary>
    public EditorSettings Editor { get; set; } = new();

    /// <summary>File operations: names, the work folder, the trash, free space, uploads, archives.</summary>
    public FileSettings Files { get; set; } = new();

    /// <summary>Keeping network folders awake: which ones, how often and how.</summary>
    public KeepAliveSettings KeepAlive { get; set; } = new();

    /// <summary>Connections to storage services and file servers.</summary>
    public ConnectionSettings Connections { get; set; } = new();

    /// <summary>The security settings that may change from the web client: the access tokens.</summary>
    public SecuritySettings Security { get; set; } = new();

    /// <summary>Sending mail: how, through which server and account, from whom, and password resets.</summary>
    public MailSettings Mail { get; set; } = new();

    /// <summary>Public shares: whether the space's accounts may give links, and their limits.</summary>
    public ShareSettings Shares { get; set; } = new();

    /// <summary>The space as a network drive (WebDAV).</summary>
    public WebDavSettings WebDav { get; set; } = new();

    /// <summary>Signing in with an OpenID Connect provider: the provider, its client, accounts and groups.</summary>
    public SingleSignOnSettings SingleSignOn { get; set; } = new();

    /// <summary>
    /// Signing in by a trusted reverse proxy's header: the headers, and whether accounts are created.
    /// </summary>
    public ProxySignInSettings ProxySignIn { get; set; } = new();

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static EditableSettings From(SfeOptions options) =>
        WithOutsideParts(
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
            },
            options
        );

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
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
        ApplyOutsideParts(options);
    }

    /// <summary>
    /// The parts that reach outside the library (connections, access tokens, mail, public shares, single sign-on,
    /// the server's name and colour)
    /// read from <paramref name="options"/>; apart from <see cref="From"/>, which would otherwise depend on too many
    /// types.
    /// </summary>
    private static EditableSettings WithOutsideParts(EditableSettings settings, SfeOptions options)
    {
        settings.Connections = ConnectionSettings.From(options.Connections);
        settings.Security = SecuritySettings.From(options.Security);
        settings.Mail = MailSettings.From(options.Mail);
        settings.Shares = ShareSettings.From(options.Shares);
        settings.WebDav = WebDavSettings.From(options.WebDav);
        settings.SingleSignOn = SingleSignOnSettings.From(options.SingleSignOn);
        settings.ProxySignIn = ProxySignInSettings.From(options.ProxySignIn);
        settings.Branding = BrandingSettings.From(options.Branding);
        return settings;
    }

    /// <summary>The parts that reach outside the library written into <paramref name="options"/>.</summary>
    private void ApplyOutsideParts(SfeOptions options)
    {
        Connections.ApplyTo(options.Connections);
        Security.ApplyTo(options.Security);
        Mail.ApplyTo(options.Mail);
        Shares.ApplyTo(options.Shares);
        WebDav.ApplyTo(options.WebDav);
        SingleSignOn.ApplyTo(options.SingleSignOn);
        ProxySignIn.ApplyTo(options.ProxySignIn);
        Branding.ApplyTo(options.Branding);
    }
}
