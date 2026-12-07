using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;

namespace Otools.Net.Sfe.Core.Options;

/// <summary>
/// Application settings, bound from the <c>Sfe</c> configuration section.
/// Saved values from the web client's Settings page override these (<see cref="SettingsFile"/>).
/// </summary>
public sealed class SfeOptions
{
    /// <summary>The configuration section of these options (<c>Sfe</c>).</summary>
    public const string SectionName = "Sfe";

    /// <summary>
    /// Library root. Every path exposed by the API is relative to it (e.g. <c>V:\</c> or <c>/srv/media</c>).
    /// A leading <c>~</c> stands for the user's home folder.
    /// </summary>
    public string Root { get; set; } = string.Empty;

    /// <summary>
    /// Optional external static server that already publishes <see cref="Root"/>: its base address (the file's
    /// path is appended) or a URL template with <c>{url}</c> and/or <c>{encodedUrl}</c> (<see cref="DataServerUrl"/>).
    /// When empty, files are streamed by the API itself through <c>/api/files/raw/{path}</c>.
    /// </summary>
    public string? DataServer { get; set; }

    /// <summary>
    /// Show files and folders flagged as hidden or system (on Linux and macOS: names starting with a dot).
    /// </summary>
    public bool ShowHiddenItems { get; set; }

    /// <summary>
    /// Portable packages started by hand open the app in the default browser once it listens (never a service). The
    /// command line's <c>--no-browser</c> keeps it closed whatever this says.
    /// </summary>
    public bool OpenBrowser { get; set; } = true;

    /// <summary>
    /// The browser opened at start (<see cref="OpenBrowser"/>) is signed in at once, with a one-time link that lasts a
    /// minute, as the server's only administrator: for an app used on this computer alone. Ignored while the server has
    /// several administrators.
    /// </summary>
    public bool FastSignIn { get; set; }

    /// <summary>
    /// The address people open SFE at (<c>https://files.example.com/</c>), for the links in messages; none: messages
    /// carry codes only. Never taken from a request (its Host header is the sender's to choose: plan D3).
    /// </summary>
    public string? PublicAddress { get; set; }

    /// <summary>
    /// The configuration file the installation page writes (library folder, listening address, ffmpeg), between
    /// <c>appsettings*.json</c> and the environment. Relative paths are resolved against the content root.
    /// </summary>
    public string InstallationFile { get; set; } = "data/installation.json";

    /// <inheritdoc cref="DatabaseOptions"/>
    public DatabaseOptions Database { get; set; } = new();

    /// <inheritdoc cref="BrowseOptions"/>
    public BrowseOptions Browse { get; set; } = new();

    /// <inheritdoc cref="SearchOptions"/>
    public SearchOptions Search { get; set; } = new();

    /// <inheritdoc cref="ScanOptions"/>
    public ScanOptions Scan { get; set; } = new();

    /// <inheritdoc cref="KeepAliveOptions"/>
    public KeepAliveOptions KeepAlive { get; set; } = new();

    /// <inheritdoc cref="FileTypeOptions"/>
    public FileTypeOptions FileTypes { get; set; } = new();

    /// <inheritdoc cref="ThumbnailOptions"/>
    public ThumbnailOptions Thumbnails { get; set; } = new();

    /// <inheritdoc cref="TrickplayOptions"/>
    public TrickplayOptions Trickplay { get; set; } = new();

    /// <inheritdoc cref="TagOptions"/>
    public TagOptions Tags { get; set; } = new();

    /// <inheritdoc cref="PlayerOptions"/>
    public PlayerOptions Player { get; set; } = new();

    /// <inheritdoc cref="StreamingOptions"/>
    public StreamingOptions Streaming { get; set; } = new();

    /// <inheritdoc cref="FileTrackingOptions"/>
    public FileTrackingOptions FileTracking { get; set; } = new();

    /// <inheritdoc cref="AppearanceOptions"/>
    public AppearanceOptions Appearance { get; set; } = new();

    /// <inheritdoc cref="BrandingOptions"/>
    public BrandingOptions Branding { get; set; } = new();

    /// <inheritdoc cref="ReadingOptions"/>
    public ReadingOptions Reading { get; set; } = new();

    /// <inheritdoc cref="TaskOptions"/>
    public TaskOptions Tasks { get; set; } = new();

    /// <inheritdoc cref="LogOptions"/>
    public LogOptions Logs { get; set; } = new();

    /// <inheritdoc cref="EditorOptions"/>
    public EditorOptions Editor { get; set; } = new();

    /// <inheritdoc cref="FileManagementOptions"/>
    public FileManagementOptions Files { get; set; } = new();

    /// <inheritdoc cref="SetupOptions"/>
    public SetupOptions Setup { get; set; } = new();

    /// <inheritdoc cref="SecurityOptions"/>
    public SecurityOptions Security { get; set; } = new();

    /// <inheritdoc cref="RightOptions"/>
    public RightOptions Rights { get; set; } = new();

    /// <inheritdoc cref="TenantOptions"/>
    public TenantOptions Tenants { get; set; } = new();

    /// <inheritdoc cref="BackupOptions"/>
    public BackupOptions Backup { get; set; } = new();

    /// <inheritdoc cref="ConnectionOptions"/>
    public ConnectionOptions Connections { get; set; } = new();

    /// <inheritdoc cref="MailOptions"/>
    public MailOptions Mail { get; set; } = new();

    /// <inheritdoc cref="ShareOptions"/>
    public ShareOptions Shares { get; set; } = new();

    /// <inheritdoc cref="WebDavOptions"/>
    public WebDavOptions WebDav { get; set; } = new();

    /// <inheritdoc cref="SingleSignOnOptions"/>
    public SingleSignOnOptions SingleSignOn { get; set; } = new();

    /// <inheritdoc cref="ProxySignInOptions"/>
    public ProxySignInOptions ProxySignIn { get; set; } = new();

    /// <inheritdoc cref="MetricsOptions"/>
    public MetricsOptions Metrics { get; set; } = new();

    /// <summary>
    /// Settings the web client cannot change at any level: the configured value applies to every library and user.
    /// Keys as the settings page names them (<c>player.seekSeconds</c>), <c>*</c> ending a prefix (<c>player.*</c>).
    /// </summary>
    public List<string> Locked { get; set; } = [];

    /// <summary>
    /// File holding the settings changed from the web client's Settings page; they take precedence over this
    /// configuration. Relative paths are resolved against the application content root.
    /// </summary>
    public string SettingsFile { get; set; } = "data/settings.json";
}
