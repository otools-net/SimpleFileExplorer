using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>
/// Reads and changes the settings exposed to the web client (see <see cref="EditableSettings"/>), by level
/// (<see cref="SettingLevel"/>). Without the accounts' database (<paramref name="layers"/> null: the Core alone, in
/// tests) there is only the server level, saved whole as before levels existed.
/// </summary>
public sealed partial class SettingsService(
    IOptionsMonitor<SfeOptions> options,
    SettingsStore store,
    SettingLayers? layers = null,
    TenantBinding? binding = null
)
{
    /// <summary>The server level: the configuration with the server settings page's values over it.</summary>
    public SettingsView Get()
    {
        if (layers is null)
            return new(EditableSettings.From(options.CurrentValue), store.IsCustomized);

        var sources = new SettingSources(
            Environment(out var locks),
            locks,
            store.Values,
            store.Locked,
            new Dictionary<string, StoredSetting>(),
            new Dictionary<string, JsonNode?>()
        );
        return View(SettingLevel.Server, sources, null);
    }

    /// <summary>
    /// The settings of a level as its page shows them: values in effect, where they come from, what may change.
    /// </summary>
    /// <param name="level">The level whose page it is.</param>
    /// <param name="tenantId">The library (tenant and user levels); null = the first library.</param>
    /// <param name="userId">The user (user level).</param>
    /// <param name="canChange">Whether the person may change a setting (their rights); null = every one.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public async Task<SettingsView> GetAsync(
        SettingLevel level,
        int? tenantId,
        int? userId,
        Func<SettingDefinition, bool>? canChange = null,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null || level == SettingLevel.Server)
        {
            return Get() with
            {
                Keys = layers is null
                    ? null
                    : SettingLayers.States(
                        SettingLayers.Resolve(ServerSources(), SettingLevel.Server),
                        SettingLevel.Server,
                        canChange
                    ),
            };
        }

        var sources = await layers.LoadAsync(Tenant(tenantId), userId, cancellationToken);
        return View(level, sources, canChange);
    }

    /// <summary>
    /// The settings a user's web client works with: the library's, with the user's preferences over them.
    /// </summary>
    public async Task<EditableSettings> GetEffectiveAsync(
        int? tenantId,
        int? userId,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null)
            return EditableSettings.From(options.CurrentValue);

        var sources = await layers.LoadAsync(Tenant(tenantId), userId, cancellationToken);
        return SettingLayers.ToSettings(SettingLayers.Resolve(sources, SettingLevel.User));
    }

    /// <summary>
    /// Normalizes and validates <paramref name="settings"/>, then saves them at the server level; they apply right
    /// away.
    /// </summary>
    /// <returns>The settings in effect, or the validation errors keyed by setting (e.g.
    /// <c>browse.maxPageSize</c>).</returns>
    public async Task<(SettingsView? View, Dictionary<string, string[]>? Errors)> SaveAsync(
        EditableSettings settings,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is not null)
            return await SaveAsync(SettingLevel.Server, null, null, settings, null, cancellationToken);

        Normalize(settings);
        var errors = Validate(settings);
        if (errors.Count > 0)
            return (null, errors);

        await store.SaveAsync(settings, cancellationToken);
        return (Get(), null);
    }

    /// <summary>
    /// Saves the settings of a level: those it may change and that differ from what it inherits (the rest follows
    /// the levels above). A change to a setting it may not change (locked above, outside its scope, no right) is an
    /// error, keyed by the setting.
    /// </summary>
    public async Task<(SettingsView? View, Dictionary<string, string[]>? Errors)> SaveAsync(
        SettingLevel level,
        int? tenantId,
        int? userId,
        EditableSettings settings,
        Func<SettingDefinition, bool>? canChange,
        CancellationToken cancellationToken = default
    )
    {
        Normalize(settings);
        var errors = Validate(settings);
        if (errors.Count > 0)
            return (null, errors);
        if (layers is null)
            throw new InvalidOperationException("Settings by level need the accounts' database.");

        var sources =
            level == SettingLevel.Server
                ? ServerSources()
                : await layers.LoadAsync(Tenant(tenantId), userId, cancellationToken);
        var resolved = SettingLayers.Resolve(sources, level);
        var states = SettingLayers.States(resolved, level, canChange);
        var submitted = SettingKeys.Flatten(SettingKeys.ToJson(settings));
        // Compared as saved: the configuration may say "" where a save says null.
        var current = Normalized(resolved, s => s.Value);
        var inherited = Normalized(resolved, s => s.Inherited);
        var kept = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var definition in SettingCatalog.All)
        {
            var key = definition.Key;
            var state = states[key];
            var value = submitted.GetValueOrDefault(key);
            if (!state.Editable)
            {
                if (!SettingKeys.Same(value, current[key]))
                    errors[key] = [Unchangeable(definition, state, level)];
                continue;
            }

            if (!SettingKeys.Same(value, inherited[key]) || state.Locked)
                kept[key] = value;
        }

        // Settings the person may not change keep the value this level gave them.
        foreach (
            var (key, state) in states.Where(s =>
                !s.Value.Editable && resolved[s.Key].Source == level && s.Value.LockedBy is null
            )
        )
        {
            kept[key] = resolved[key].Value;
        }

        if (errors.Count > 0)
            return (null, errors);

        await WriteAsync(new SettingScope(level, tenantId, userId), kept, sources, cancellationToken);
        return (await GetAsync(level, tenantId, userId, canChange, cancellationToken), null);
    }

    /// <summary>
    /// Saves only the settings named in <paramref name="changes"/> at a level; what the level stores for the others
    /// stays as it is. Unlike
    /// <see cref="SaveAsync(SettingLevel, int?, int?, EditableSettings, Func{SettingDefinition, bool}?, CancellationToken)"/>,
    /// which takes every value, a page holding values loaded before another level changed cannot pin them here: an
    /// inherited value nobody touched keeps following the levels above. The values are checked together with those in
    /// effect (a page size against the largest page), and nothing is written when any check fails.
    /// </summary>
    public async Task<(SettingsView? View, Dictionary<string, string[]>? Errors)> SaveChangesAsync(
        SettingLevel level,
        int? tenantId,
        int? userId,
        SettingChanges changes,
        Func<SettingDefinition, bool>? canChange,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null || level is not (SettingLevel.Server or SettingLevel.Tenant or SettingLevel.User))
            throw new InvalidOperationException("Settings by level need the accounts' database.");

        var sources =
            level == SettingLevel.Server
                ? ServerSources()
                : await layers.LoadAsync(Tenant(tenantId), userId, cancellationToken);
        var change = LevelChange.Of(level, sources, changes, canChange);
        if (change.Read() is not { } settings)
            return (null, change.Errors);

        Normalize(settings);
        change.WriteOver(settings, Validate(settings));
        if (change.Errors.Count > 0)
            return (null, change.Errors);

        await SaveLayerAsync(change, layers, tenantId, userId, cancellationToken);
        return (await GetAsync(level, tenantId, userId, canChange, cancellationToken), null);
    }

    /// <summary>Stores the level's own values of <paramref name="change"/>, and its locks.</summary>
    private async Task SaveLayerAsync(
        LevelChange change,
        SettingLayers layers,
        int? tenantId,
        int? userId,
        CancellationToken cancellationToken
    )
    {
        switch (change.Level)
        {
            case SettingLevel.Server:
                await store.SaveLayerAsync(
                    change.Layer,
                    change.ToLock.Count + change.ToUnlock.Count > 0 ? change.Locked : store.Locked,
                    cancellationToken
                );
                layers.NotifyChanged();
                break;
            case SettingLevel.Tenant:
                var tenant = Tenant(tenantId) ?? throw new InvalidOperationException("No library yet.");
                await layers.Rows.SaveTenantAsync(tenant, change.TenantRows(), cancellationToken);
                break;
            default:
                await layers.Rows.SaveUserAsync(
                    userId ?? throw new InvalidOperationException("No user."),
                    change.Layer,
                    cancellationToken
                );
                break;
        }
    }

    /// <summary>Back to the values of the configuration files.</summary>
    public SettingsView Reset()
    {
        store.Reset();
        layers?.NotifyChanged();
        return Get();
    }

    /// <summary>
    /// Forgets a level's values (and locks): the levels above apply again. Settings the person may not change keep
    /// their value.
    /// </summary>
    public async Task<SettingsView> ResetAsync(
        SettingLevel level,
        int? tenantId,
        int? userId,
        Func<SettingDefinition, bool>? canChange,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null || level == SettingLevel.Server)
        {
            return Reset() with
            {
                Keys = layers is null
                    ? null
                    : SettingLayers.States(
                        SettingLayers.Resolve(ServerSources(), SettingLevel.Server),
                        SettingLevel.Server,
                        canChange
                    ),
            };
        }

        var sources = await layers.LoadAsync(Tenant(tenantId), userId, cancellationToken);
        if (level == SettingLevel.Tenant)
        {
            var tenant = Tenant(tenantId) ?? throw new InvalidOperationException("No library yet.");
            var kept = sources
                .Tenant.Where(r =>
                    SettingCatalog.Find(r.Key) is { } definition && canChange?.Invoke(definition) == false
                )
                .ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal);
            await layers.Rows.SaveTenantAsync(tenant, kept, cancellationToken);
        }
        else if (userId is { } user)
        {
            await layers.Rows.SaveUserAsync(user, new Dictionary<string, JsonNode?>(), cancellationToken);
        }

        return await GetAsync(level, tenantId, userId, canChange, cancellationToken);
    }

    /// <summary>The library named, else the one these services work for, else the first one.</summary>
    private int? Tenant(int? tenantId) => tenantId ?? binding?.TenantId ?? layers?.DefaultTenantId();

    private SettingsView View(SettingLevel level, SettingSources sources, Func<SettingDefinition, bool>? canChange)
    {
        var resolved = SettingLayers.Resolve(sources, level);
        var customized = level switch
        {
            SettingLevel.Server => store.IsCustomized,
            SettingLevel.Tenant => sources.Tenant.Count > 0,
            SettingLevel.User => sources.User.Count > 0,
            _ => false,
        };
        return new SettingsView(
            SettingLayers.ToSettings(resolved),
            customized,
            level,
            SettingLayers.States(resolved, level, canChange)
        );
    }

    private SettingSources ServerSources() =>
        new(
            Environment(out var locks),
            locks,
            store.Values,
            store.Locked,
            new Dictionary<string, StoredSetting>(),
            new Dictionary<string, JsonNode?>()
        );

    private IReadOnlyDictionary<string, JsonNode?> Environment(out IReadOnlyCollection<string> locks)
    {
        var configured = layers!.Configured();
        locks = configured.Locked;
        return SettingKeys.Flatten(SettingKeys.ToJson(EditableSettings.From(configured)));
    }

    /// <summary>Stores <paramref name="values"/> as the level's own values, for its library or user.</summary>
    private async Task WriteAsync(
        SettingScope scope,
        Dictionary<string, JsonNode?> values,
        SettingSources sources,
        CancellationToken cancellationToken
    )
    {
        switch (scope.Level)
        {
            case SettingLevel.Server:
                await store.SaveLayerAsync(values, store.Locked, cancellationToken);
                layers!.NotifyChanged();
                break;
            case SettingLevel.Tenant:
                var tenant = Tenant(scope.TenantId) ?? throw new InvalidOperationException("No library yet.");
                // Locked settings keep their row (the lock pins the value) even when it equals the inherited one.
                var rows = values.ToDictionary(
                    v => v.Key,
                    v => new StoredSetting(v.Value, sources.Tenant.GetValueOrDefault(v.Key)?.Locked ?? false),
                    StringComparer.Ordinal
                );
                await layers!.Rows.SaveTenantAsync(tenant, rows, cancellationToken);
                break;
            case SettingLevel.User:
                await layers!.Rows.SaveUserAsync(
                    scope.UserId ?? throw new InvalidOperationException("No user."),
                    values,
                    cancellationToken
                );
                break;
            default:
                throw new InvalidOperationException("The environment level is set in the configuration only.");
        }
    }

    /// <summary>The errors of <paramref name="s"/> by key; none when it can be saved.</summary>
    internal static Dictionary<string, string[]> Validate(EditableSettings s) => SettingsValidation.Errors(s);
}
