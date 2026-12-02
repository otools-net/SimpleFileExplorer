using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>
/// The settings by level (<see cref="SettingLevel"/>): the configuration's, then the server settings page's
/// (<see cref="SettingsStore"/>), then a library's and a user's (<see cref="SettingRows"/>). Each level applies to the
/// settings its scope reaches (<see cref="SettingCatalog"/>) and that no level above locked. A library's services see
/// the levels down to the library's (<see cref="ApplyTo"/>); a user's preferences are only applied for the web client.
/// </summary>
public sealed class SettingLayers : IOptionsChangeTokenSource<SfeOptions>
{
    private readonly IConfiguration _configuration;
    private readonly SettingsStore _server;
    private readonly SettingRows _rows;
    private readonly ILogger<SettingLayers> _logger;
    private CancellationTokenSource _changed = new();

    /// <summary>
    /// <see cref="ServerLevel"/> as last resolved (about a millisecond and a half of work, asked on every request made
    /// with an access token), with the <see cref="_serverVersion"/> it was resolved at. Shared: never changed.
    /// </summary>
    private Tuple<long, SfeOptions>? _serverLevel;

    /// <summary>Moves when the configuration reloads or the server settings page saves.</summary>
    private long _serverVersion;

    /// <summary>
    /// Watches the configuration, the settings file and the libraries' saves, to signal the options again.
    /// </summary>
    public SettingLayers(
        IConfiguration configuration,
        SettingsStore server,
        SettingRows rows,
        AccessChanges changes,
        ILogger<SettingLayers> logger
    )
    {
        _configuration = configuration;
        _server = server;
        _rows = rows;
        _logger = logger;
        changes.TenantSettingsChanged += _ => NotifyChanged();
        ChangeToken.OnChange(configuration.GetReloadToken, ServerLevelChanged);
        ChangeToken.OnChange(server.GetChangeToken, ServerLevelChanged);
    }

    /// <summary>The server level: the settings file of the server settings page.</summary>
    public SettingsStore Server => _server;

    /// <summary>The libraries' and users' levels, in the database.</summary>
    public SettingRows Rows => _rows;

    /// <summary>The options it signals: the unnamed <see cref="SfeOptions"/>.</summary>
    public string? Name => Microsoft.Extensions.Options.Options.DefaultName;

    /// <summary>Fires when a level changes (<see cref="NotifyChanged"/>).</summary>
    public IChangeToken GetChangeToken() => new CancellationChangeToken(_changed.Token);

    /// <summary>
    /// The settings of the configuration alone (the environment level), with the defaults the options add to it.
    /// The same for every library: what differs between libraries (root, index) is not a setting of the web client.
    /// </summary>
    public SfeOptions Configured()
    {
        var options = new SfeOptions();
        var section = _configuration.GetSection(SfeOptions.SectionName);
        section.Bind(options);
        Connections.SignIns.ProviderApps.Read(_configuration, options);
        options.FileTypes.ApplyDefaults(list => section.GetSection($"{nameof(SfeOptions.FileTypes)}:{list}").Exists());
        return options;
    }

    /// <summary>The library the services of the configuration belong to, when they don't name one.</summary>
    public int? DefaultTenantId() => _rows.DefaultTenantId();

    /// <summary>
    /// Applies the server's and the library's levels over <paramref name="options"/>, which hold the configuration's
    /// values (a post-configuration of the library's options).
    /// </summary>
    public void ApplyTo(SfeOptions options, int? tenantId)
    {
        try
        {
            var environment = SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(options)));
            var tenant = tenantId ?? _rows.DefaultTenantId();
            var sources = new SettingSources(
                environment,
                options.Locked,
                _server.Values,
                _server.Locked,
                tenant is { } id ? _rows.ForTenant(id) : new Dictionary<string, StoredSetting>(),
                new Dictionary<string, JsonNode?>()
            );
            ToSettings(Resolve(sources, SettingLevel.Tenant)).ApplyTo(options);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            _logger.LogWarning(ex, "Ignoring the saved settings: they don't match the expected format");
        }
    }

    /// <summary>
    /// The settings in effect for the whole server: the configuration's, then the server settings page's, without
    /// reading the database (what the server's own services use, e.g. the log, also while the database is down).
    /// Kept until the configuration reloads or the server settings are saved; the answer is shared: read it only.
    /// </summary>
    public SfeOptions ServerLevel()
    {
        // Read before resolving: a change while it resolves leaves an older version, resolved again next time.
        var version = Interlocked.Read(ref _serverVersion);
        if (Volatile.Read(ref _serverLevel) is { } kept && kept.Item1 == version)
            return kept.Item2;
        var options = ResolveServerLevel();
        Volatile.Write(ref _serverLevel, Tuple.Create(version, options));
        return options;
    }

    private SfeOptions ResolveServerLevel()
    {
        var options = Configured();
        try
        {
            var sources = new SettingSources(
                SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(options))),
                options.Locked,
                _server.Values,
                _server.Locked,
                new Dictionary<string, StoredSetting>(),
                new Dictionary<string, JsonNode?>()
            );
            ToSettings(Resolve(sources, SettingLevel.Server)).ApplyTo(options);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            _logger.LogWarning(ex, "Ignoring the saved settings: they don't match the expected format");
        }

        return options;
    }

    /// <summary>The values of every level for a library (null: the first one) and a user (null: none).</summary>
    public async Task<SettingSources> LoadAsync(
        int? tenantId,
        int? userId,
        CancellationToken cancellationToken = default
    )
    {
        var configured = Configured();
        var tenant = tenantId ?? _rows.DefaultTenantId();
        return new SettingSources(
            SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(configured))),
            configured.Locked,
            _server.Values,
            _server.Locked,
            tenant is { } id ? _rows.ForTenant(id) : new Dictionary<string, StoredSetting>(),
            userId is { } user ? await _rows.ForUserAsync(user, cancellationToken) : new Dictionary<string, JsonNode?>()
        );
    }

    /// <summary>Every setting in effect at <paramref name="level"/>, with where it comes from.</summary>
    public static Dictionary<string, ResolvedSetting> Resolve(SettingSources sources, SettingLevel level)
    {
        var resolved = new Dictionary<string, ResolvedSetting>(StringComparer.Ordinal);
        foreach (var definition in SettingCatalog.All)
        {
            var key = definition.Key;
            var value = sources.Environment.GetValueOrDefault(key);
            var source = SettingLevel.Environment;
            SettingLevel? lockedAt = sources.EnvironmentLocks.Any(p => SettingCatalog.Matches(p, key))
                ? SettingLevel.Environment
                : null;
            var inherited = value;

            // Each level in turn: what it inherits is the value before its own applies.
            for (var current = SettingLevel.Server; current <= level; current++)
            {
                if (current == level)
                    inherited = value;
                if (
                    lockedAt is not null
                    || current > definition.Scope
                    || (current == SettingLevel.Server && definition.PerLibrary)
                )
                {
                    continue;
                }

                switch (current)
                {
                    case SettingLevel.Server:
                        if (sources.Server.TryGetValue(key, out var server))
                            (value, source) = (server, SettingLevel.Server);
                        if (definition.Scope > SettingLevel.Server && sources.ServerLocks.Contains(key))
                            lockedAt = SettingLevel.Server;
                        break;
                    case SettingLevel.Tenant when sources.Tenant.TryGetValue(key, out var tenant):
                        (value, source) = (tenant.Value, SettingLevel.Tenant);
                        if (tenant.Locked && definition.Scope > SettingLevel.Tenant)
                            lockedAt = SettingLevel.Tenant;
                        break;
                    case SettingLevel.User when sources.User.TryGetValue(key, out var user):
                        (value, source) = (user, SettingLevel.User);
                        break;
                }
            }

            resolved[key] = new ResolvedSetting(value, source, lockedAt, inherited);
        }

        return resolved;
    }

    /// <summary>How each setting shows on the page of <paramref name="level"/>.</summary>
    /// <param name="resolved">The settings in effect, with where each comes from.</param>
    /// <param name="level">The page's level.</param>
    /// <param name="canChange">Whether the person may change a setting at all (their rights); null = every one.</param>
    public static Dictionary<string, SettingState> States(
        Dictionary<string, ResolvedSetting> resolved,
        SettingLevel level,
        Func<SettingDefinition, bool>? canChange = null
    )
    {
        var states = new Dictionary<string, SettingState>(StringComparer.Ordinal);
        foreach (var definition in SettingCatalog.All)
        {
            var setting = resolved[definition.Key];
            var lockedAbove = setting.LockedAt is { } at && at < level ? at : (SettingLevel?)null;
            var inScope = level <= definition.Scope && !(definition.PerLibrary && level == SettingLevel.Server);
            var editable =
                inScope
                && lockedAbove is null
                && level > SettingLevel.Environment
                && (canChange?.Invoke(definition) ?? true);
            states[definition.Key] = new SettingState(
                definition.Scope,
                setting.Source,
                editable,
                editable && level < definition.Scope,
                setting.LockedAt == level,
                lockedAbove,
                setting.Inherited
            );
        }

        return states;
    }

    /// <summary>The settings in effect, as one object.</summary>
    public static EditableSettings ToSettings(Dictionary<string, ResolvedSetting> resolved)
    {
        var json = new JsonObject();
        foreach (var (key, setting) in resolved)
            SettingKeys.Set(json, key, setting.Value);
        return SettingKeys.FromJson(json);
    }

    /// <summary>
    /// Settings that hold paths inside a library (<see cref="SettingDefinition.PerLibrary"/>) were server settings
    /// before libraries existed: they move to the first library, whose folders they name, and leave the settings file.
    /// </summary>
    public async Task MovePerLibrarySettingsAsync(int defaultTenantId, CancellationToken cancellationToken = default)
    {
        var saved = _server.Values;
        var perLibrary = SettingCatalog.All.Where(d => d.PerLibrary && saved.ContainsKey(d.Key)).ToList();
        if (perLibrary.Count == 0)
            return;

        var environment = SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(Configured())));
        var rows = _rows.ForTenant(defaultTenantId).ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal);
        foreach (
            var definition in perLibrary.Where(d =>
                !rows.ContainsKey(d.Key) && !SettingKeys.Same(saved[d.Key], environment.GetValueOrDefault(d.Key))
            )
        )
        {
            rows[definition.Key] = new StoredSetting(saved[definition.Key], false);
        }

        await _rows.SaveTenantAsync(defaultTenantId, rows, cancellationToken);

        var remaining = saved
            .Where(v => perLibrary.All(d => d.Key != v.Key))
            .ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);
        await _server.SaveLayerAsync(remaining, _server.Locked, cancellationToken);
        NotifyChanged();
        _logger.LogWarning(
            "Moved the settings {Settings} from {File} to the first library's own settings",
            string.Join(", ", perLibrary.Select(d => d.Key)),
            _server.FilePath
        );
    }

    /// <summary>
    /// The default of <paramref name="key"/> changed from <paramref name="previous"/> (an update): the libraries that
    /// took the default, with no value of their own nor one of the server's or the configuration's, keep the previous
    /// one as their own. A server lock without a value (the default locked for every library) gets it as the server's.
    /// Idempotent: once kept, the libraries have their value.
    /// </summary>
    /// <returns>How many libraries keep the previous value (all of them for a server lock); 0 when the configuration
    /// sets or locks it.</returns>
    public async Task<int> KeepPreviousDefaultAsync(
        string key,
        JsonNode previous,
        IReadOnlyCollection<int> tenantIds,
        CancellationToken cancellationToken = default
    )
    {
        if (SettingCatalog.Find(key) is null)
            throw new ArgumentException($"Unknown setting {key}", nameof(key));

        var configured = _configuration.GetSection($"{SfeOptions.SectionName}:{key.Replace('.', ':')}").Exists();
        if (
            configured
            || Configured().Locked.Any(pattern => SettingCatalog.Matches(pattern, key))
            || _server.Values.ContainsKey(key)
        )
        {
            return 0;
        }

        if (_server.Locked.Contains(key))
        {
            await SaveServerValueAsync(key, previous, cancellationToken);
            return tenantIds.Count;
        }

        var kept = 0;
        foreach (var tenantId in tenantIds)
        {
            var rows = _rows.ForTenant(tenantId);
            if (rows.ContainsKey(key))
                continue;
            await _rows.SaveTenantAsync(
                tenantId,
                new Dictionary<string, StoredSetting>(rows, StringComparer.Ordinal)
                {
                    [key] = new(previous.DeepClone(), false),
                },
                cancellationToken
            );
            kept++;
        }

        return kept;
    }

    /// <summary>
    /// Sets one setting at the server level, outside the settings page (the setup's choices): kept only when it
    /// differs from the configuration's value. Nothing changes when the configuration locks it.
    /// </summary>
    /// <returns>The value applies now.</returns>
    public async Task<bool> SaveServerValueAsync(
        string key,
        JsonNode? value,
        CancellationToken cancellationToken = default
    )
    {
        var configured = Configured();
        if (SettingCatalog.Find(key) is null || configured.Locked.Any(pattern => SettingCatalog.Matches(pattern, key)))
            return false;

        var environment = SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(configured)));
        var values = _server.Values.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);
        if (SettingKeys.Same(value, environment.GetValueOrDefault(key)) && !_server.Locked.Contains(key))
            values.Remove(key);
        else
            values[key] = value?.DeepClone();
        await _server.SaveLayerAsync(values, _server.Locked, cancellationToken);
        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Signals the libraries' options after a save of the server level (the libraries' own saves signal through
    /// <see cref="AccessChanges"/>).
    /// </summary>
    private void ServerLevelChanged() => Interlocked.Increment(ref _serverVersion);

    /// <summary>Tells the options' users that a level changed: they read their options again.</summary>
    public void NotifyChanged()
    {
        var previous = Interlocked.Exchange(ref _changed, new CancellationTokenSource());
        previous.Cancel();
        previous.Dispose();
    }
}
