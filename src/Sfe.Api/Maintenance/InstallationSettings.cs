using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Maintenance;

/// <summary>
/// The few settings of the installation that a person setting SFE up needs, written from the web (with the setup code)
/// into an app-managed configuration file (<see cref="FileKey"/>, default <c>data/installation.json</c>), so that
/// nobody has to edit JSON by hand. That file comes after <c>appsettings*.json</c> and before the environment and the
/// command line (Program.cs): what whoever runs the server sets there still wins, and shows as locked. Only
/// <see cref="Keys"/> may be written; the database, caches, keys and security stay in the configuration files.
/// </summary>
public sealed partial class InstallationSettings
{
    /// <summary>The setting naming the installation file.</summary>
    public const string FileKey = $"{SfeOptions.SectionName}:InstallationFile";

    /// <summary>The installation file when none is named.</summary>
    public const string DefaultFile = "data/installation.json";

    /// <summary>The first library's folder.</summary>
    public const string RootKey = $"{SfeOptions.SectionName}:{nameof(SfeOptions.Root)}";

    /// <summary>The listening addresses.</summary>
    public const string UrlsKey = "Urls";

    /// <summary>The ffmpeg program.</summary>
    public const string FfmpegKey =
        $"{SfeOptions.SectionName}:{nameof(SfeOptions.Thumbnails)}:{nameof(ThumbnailOptions.FfmpegPath)}";

    /// <summary>How the server is used.</summary>
    public const string ModeKey = ServerModes.Key;

    /// <summary>Whether requests must come over https.</summary>
    public const string RequireHttpsKey = ExposureCheck.RequireHttpsKey;

    /// <summary>Whether SFE announces its name on the local network.</summary>
    public const string LocalNameEnabledKey = LocalNameSettings.EnabledKey;

    /// <summary>The name announced, without <c>.local</c>.</summary>
    public const string LocalNameKey = LocalNameSettings.NameKey;

    /// <summary>The keys the file may hold.</summary>
    public static readonly IReadOnlyList<string> Keys =
    [
        RootKey,
        UrlsKey,
        FfmpegKey,
        ModeKey,
        RequireHttpsKey,
        LocalNameEnabledKey,
        LocalNameKey,
    ];

    /// <summary>Kestrel's default when nothing sets <c>Urls</c>.</summary>
    private const string DefaultUrls = "http://localhost:5000";

    private readonly IConfiguration _configuration;
    private readonly string _startUrls;
    private readonly bool _startRequireHttps; // the cookie's policy and HSTS are set up at start (Program.cs)
    private readonly string _startLocalName; // the announcer decides once, at start (LocalNameAnnouncer)
    private readonly Lock _lock = new();

    /// <summary>The installation settings of the configuration, with the file they are written to.</summary>
    public InstallationSettings(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _configuration = configuration;
        FilePath = ResolvePath(configuration, environment.ContentRootPath);
        _startUrls = configuration[UrlsKey] ?? DefaultUrls;
        _startRequireHttps = configuration.GetValue<bool>(RequireHttpsKey);
        _startLocalName = LocalNameNow();
    }

    /// <summary>Full path of the file.</summary>
    public string FilePath { get; }

    /// <summary>Full path of the file from a configuration (Program.cs adds it before the host exists).</summary>
    public static string ResolvePath(IConfiguration configuration, string contentRootPath) =>
        Path.GetFullPath(
            LibraryPaths.ExpandHome(configuration[FileKey] is { Length: > 0 } file ? file : DefaultFile),
            contentRootPath
        );

    /// <summary>
    /// Inserts the file in <paramref name="configuration"/> right after the last <c>appsettings*.json</c>: before the
    /// environment variables and the command line, which keep the last word.
    /// </summary>
    public static JsonConfigurationSource AddTo(IConfigurationBuilder configuration, string path)
    {
        var source = new JsonConfigurationSource
        {
            Path = path,
            Optional = true,
            ReloadOnChange = true,
        };
        // Watches the nearest existing folder: the data folder may not exist yet.
        source.ResolveFileProvider();
        configuration.Sources.Insert(AfterAppSettings(configuration), source);
        return source;
    }

    /// <summary>Where a source after the <c>appsettings*.json</c> files goes.</summary>
    public static int AfterAppSettings(IConfigurationBuilder configuration)
    {
        var last = -1;
        for (var i = 0; i < configuration.Sources.Count; i++)
        {
            if (
                configuration.Sources[i] is JsonConfigurationSource { Path: { } path }
                && Path.GetFileName(path).StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)
            )
            {
                last = i;
            }
        }

        return last >= 0 ? last + 1 : 0;
    }

    /// <summary>
    /// The installation settings as the page shows them: values, where each comes from, what ffmpeg is found.
    /// </summary>
    public async Task<InstallationView> DescribeAsync(CancellationToken cancellationToken = default)
    {
        var root = Field(RootKey);
        var urls = Field(UrlsKey) is { Value: null } unset ? unset with { Value = DefaultUrls } : Field(UrlsKey);
        var (port, network) = ParseUrls(urls.Value);
        var ffmpeg = Field(FfmpegKey) is { Value: null } noFfmpeg
            ? noFfmpeg with
            {
                Value = new ThumbnailOptions().FfmpegPath,
            }
            : Field(FfmpegKey);
        var found = Ffmpeg.Find(ffmpeg.Value);
        var version = found is null ? null : await Ffmpeg.ProbeVersionAsync(found, cancellationToken);
        var rootPath = root.Value is { Length: > 0 } configured ? Full(configured) : null;
        return new InstallationView(
            root with
            {
                Value = rootPath ?? root.Value,
            },
            rootPath is not null && Directory.Exists(rootPath),
            urls,
            port,
            network,
            ffmpeg,
            found,
            version,
            RestartRequired(urls.Value),
            Field(ModeKey),
            ServerModes.InEffect(_configuration),
            RequireHttps: Field(RequireHttpsKey),
            LocalName: new LocalNameView(Field(LocalNameEnabledKey), Field(LocalNameKey), LocalNameState.Off)
        );
    }

    /// <summary>A value read only at start differs from the start's: the address, https only, the local name.</summary>
    private bool RestartRequired(string? urls) =>
        !string.Equals(urls, _startUrls, StringComparison.OrdinalIgnoreCase)
        || _configuration.GetValue<bool>(RequireHttpsKey) != _startRequireHttps
        || LocalNameNow() != _startLocalName;

    private string LocalNameNow() =>
        LocalNameSettings.IsEnabled(_configuration) ? LocalNameSettings.Name(_configuration) : "";

    /// <summary>
    /// The value of a key and whether something else decides it: a source after the file, or, on an External server,
    /// the configuration alone for the library folder and ffmpeg (what runs and where data lives is not chosen from the
    /// web).
    /// </summary>
    private InstallationField Field(string key)
    {
        var value = _configuration[key];
        if (SetByConfiguration(key) is { } source)
            return new InstallationField(value, true, source);
        if (key is RootKey or FfmpegKey && ServerModes.InEffect(_configuration) == ServerMode.External)
        {
            return new InstallationField(
                value,
                true,
                $"the server's configuration (External mode: "
                    + $"{(key == RootKey ? "Sfe__Root" : "Sfe__Thumbnails__FfmpegPath")} in its environment, "
                    + $"or appsettings.json)"
            );
        }

        return new InstallationField(value, false, null);
    }

    /// <summary>The installation file itself gives <paramref name="key"/> (whatever comes after it).</summary>
    public bool FileHolds(string key) =>
        _configuration is IConfigurationRoot root
        && root.Providers.Any(provider => IsOurs(provider) && provider.TryGet(key, out _));

    /// <summary>
    /// A source after the file that gives <paramref name="key"/>, in words (an environment variable, the command
    /// line...); null when none does.
    /// </summary>
    public string? SetByConfiguration(string key)
    {
        if (_configuration is not IConfigurationRoot root)
            return null;

        var providers = root.Providers.ToList();
        var ours = providers.FindIndex(IsOurs);
        for (var i = providers.Count - 1; i > ours && ours >= 0; i--)
        {
            if (providers[i].TryGet(key, out _))
                return Describe(providers[i]);
        }

        return null;
    }

    private bool IsOurs(IConfigurationProvider provider) =>
        provider is JsonConfigurationProvider { Source: { Path: { } path, FileProvider: { } files } }
        && files.GetFileInfo(path).PhysicalPath is { } physical
        && string.Equals(Path.GetFullPath(physical), FilePath, StringComparison.OrdinalIgnoreCase);

    private static string Describe(IConfigurationProvider provider) =>
        provider switch
        {
            EnvironmentVariablesConfigurationProvider => "an environment variable of the server",
            CommandLineConfigurationProvider => "the server's command line",
            _ => "the server's configuration",
        };

    private static string FieldName(string key) =>
        key switch
        {
            RootKey => "root",
            UrlsKey => "port",
            ModeKey => "mode",
            RequireHttpsKey => "requireHttps",
            LocalNameEnabledKey => "announceName",
            LocalNameKey => "localName",
            _ => "ffmpegPath",
        };

    /// <summary>
    /// What a new install starts with when nothing in the configuration says otherwise: written to the file once, by
    /// the setup (plan 6.3, decision D9), so that installs made before keep what they had.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> NewInstallDefaults = new Dictionary<string, string>
    {
        ["Sfe:Security:LinksOutsideLibrary"] = "ReadOnly",
    };

    /// <summary>
    /// Writes <see cref="NewInstallDefaults"/> the configuration doesn't set already; answers those written.
    /// </summary>
    public IReadOnlyList<string> WriteNewInstallDefaults()
    {
        var missing = NewInstallDefaults.Where(pair => _configuration[pair.Key] is null).ToList();
        if (missing.Count > 0)
            Write(missing.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));
        return [.. missing.Select(pair => pair.Key)];
    }

    /// <summary>Merges <paramref name="values"/> into the file (null removes a key) and reloads it at once.</summary>
    private void Write(Dictionary<string, string?> values)
    {
        lock (_lock)
        {
            JsonObject file;
            try
            {
                file = File.Exists(FilePath) ? JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject ?? [] : [];
            }
            catch (JsonException)
            {
                // Only this page writes it: a damaged one is started again.
                file = [];
            }

            foreach (var (key, value) in values)
                SetPath(file, key.Split(':'), value);

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            FileReplacing.Move(temporary, FilePath);

            // The file watcher would reload it a moment later: the caller restarts the libraries now.
            if (_configuration is IConfigurationRoot root)
            {
                foreach (var provider in root.Providers.Where(IsOurs))
                    provider.Load();
            }
        }
    }

    private static void SetPath(JsonObject node, string[] path, string? value)
    {
        for (var i = 0; i < path.Length - 1; i++)
        {
            if (node[path[i]] is not JsonObject child)
            {
                if (value is null)
                    return;
                node[path[i]] = child = [];
            }

            node = child;
        }

        if (value is null)
            node.Remove(path[^1]);
        else
            node[path[^1]] = value;
    }

    /// <summary>The port of the first address, and whether it listens beyond this computer.</summary>
    internal static (int Port, bool Network) ParseUrls(string? urls)
    {
        var first = (urls ?? DefaultUrls)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()
            ?? DefaultUrls;
        // "http://*:5080" and "http://+:5080" aren't valid URIs: read host and port by hand.
        var rest = first.Contains("://", StringComparison.Ordinal)
            ? first[(first.IndexOf("://", StringComparison.Ordinal) + 3)..]
            : first;
        rest = rest.Split('/', 2)[0];
        var colon = rest.LastIndexOf(':');
        var host = colon > 0 && !rest.EndsWith(']') ? rest[..colon] : rest;
        var port =
            colon > 0 && int.TryParse(rest[(colon + 1)..], out var parsed) ? parsed
            : first.StartsWith("https", StringComparison.OrdinalIgnoreCase) ? 443
            : 80;
        var local = host is "localhost" or "127.0.0.1" or "[::1]";
        return (port, !local);
    }

    private static string Full(string path) => LibraryPaths.NormalizeRoot(path);

    private static bool CanList(string folder)
    {
        try
        {
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            entries.MoveNext();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
