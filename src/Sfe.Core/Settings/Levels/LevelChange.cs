using System.Text.Json;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>
/// One change of settings at a level (<see cref="SettingsService.SaveChangesAsync"/>): the keys refused, the values in
/// effect with the changes written over them, and the level's own values as they will be stored.
/// </summary>
internal sealed class LevelChange
{
    private readonly Dictionary<string, JsonNode?> _known;

    private LevelChange(
        SettingLevel level,
        SettingSources sources,
        Dictionary<string, ResolvedSetting> resolved,
        Dictionary<string, SettingState> states,
        SettingChanges changes
    )
    {
        Level = level;
        Sources = sources;
        Resolved = resolved;
        States = states;
        Submitted = changes.Values ?? new Dictionary<string, JsonNode?>();
        ToLock = (changes.Lock ?? []).ToHashSet(StringComparer.Ordinal);
        ToUnlock = (changes.Unlock ?? []).ToHashSet(StringComparer.Ordinal);
        _known = Submitted
            .Where(s => SettingCatalog.Find(s.Key) is not null)
            .ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
    }

    public SettingLevel Level { get; }
    public SettingSources Sources { get; }
    public Dictionary<string, ResolvedSetting> Resolved { get; }
    public Dictionary<string, SettingState> States { get; }
    public IReadOnlyDictionary<string, JsonNode?> Submitted { get; }
    public HashSet<string> ToLock { get; }
    public HashSet<string> ToUnlock { get; }

    /// <summary>The refusals by key; a key keeps the first one, but for a lock and an unlock asked at once.</summary>
    public Dictionary<string, string[]> Errors { get; } = [];

    /// <summary>Every value in effect after the change, normalized.</summary>
    public Dictionary<string, JsonNode?> Normalized { get; private set; } = [];

    /// <summary>What the level inherits for each key, normalized.</summary>
    public Dictionary<string, JsonNode?> Inherited { get; private set; } = [];

    /// <summary>The keys locked at the level once the change is saved.</summary>
    public HashSet<string> Locked { get; private set; } = [];

    /// <summary>The level's own values, as stored, with each change written over.</summary>
    public Dictionary<string, JsonNode?> Layer { get; private set; } = [];

    /// <summary>The change asked, its keys and locks already checked (<see cref="Errors"/>).</summary>
    public static LevelChange Of(
        SettingLevel level,
        SettingSources sources,
        SettingChanges changes,
        Func<SettingDefinition, bool>? canChange
    )
    {
        var resolved = SettingLayers.Resolve(sources, level);
        var states = SettingLayers.States(resolved, level, canChange);
        var change = new LevelChange(level, sources, resolved, states, changes);
        change.RefuseKeys();
        return change;
    }

    /// <summary>
    /// The values in effect with the changes over them; null when one has the wrong type for its setting (listed).
    /// </summary>
    public EditableSettings? Read()
    {
        var candidate = new JsonObject();
        foreach (var (key, setting) in Resolved)
            SettingKeys.Set(candidate, key, setting.Value);
        foreach (var (key, value) in _known)
            SettingKeys.Set(candidate, key, value);
        try
        {
            return SettingKeys.FromJson(candidate);
        }
        catch (JsonException)
        {
            foreach (var key in _known.Keys.Where(k => !Readable(k, _known[k])))
                Errors[key] = ["This value has the wrong type for this setting."];
            return null;
        }
    }

    /// <summary>
    /// Takes in the checks of <paramref name="settings"/> (normalized), then writes each change over the level's own
    /// values: removed when it is the inherited value and not locked, refused when the level cannot change it.
    /// </summary>
    public void WriteOver(EditableSettings settings, Dictionary<string, string[]> checks)
    {
        foreach (var (key, messages) in checks)
            Errors.TryAdd(key, messages);
        Normalized = SettingKeys.Flatten(SettingKeys.ToJson(settings));
        var current = SettingsService.Normalized(Resolved, s => s.Value);
        Inherited = SettingsService.Normalized(Resolved, s => s.Inherited);

        Locked = States.Where(s => s.Value.Locked).Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        Locked.UnionWith(ToLock);
        Locked.ExceptWith(ToUnlock);

        Layer = Level switch
        {
            SettingLevel.Server => Sources.Server.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal),
            SettingLevel.Tenant => Sources.Tenant.ToDictionary(v => v.Key, v => v.Value.Value, StringComparer.Ordinal),
            _ => Sources.User.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal),
        };
        foreach (var key in _known.Keys)
            WriteOver(key, current[key]);
    }

    /// <summary>The library's rows: a new lock pins the value in effect, an unlocked inherited value goes.</summary>
    public Dictionary<string, StoredSetting> TenantRows()
    {
        foreach (var key in ToLock.Where(k => !Layer.ContainsKey(k)))
            Layer[key] = Normalized[key];
        var rows = Layer.ToDictionary(
            v => v.Key,
            v => new StoredSetting(v.Value, Locked.Contains(v.Key)),
            StringComparer.Ordinal
        );
        foreach (var key in ToUnlock.Where(k => rows.ContainsKey(k) && SettingKeys.Same(rows[k].Value, Inherited[k])))
            rows.Remove(key);
        return rows;
    }

    private void RefuseKeys()
    {
        foreach (var key in Submitted.Keys.Where(k => SettingCatalog.Find(k) is null))
            Errors[key] = ["There is no such setting."];
        foreach (
            var key in ToLock
                .Concat(ToUnlock)
                .Where(k => Level == SettingLevel.User || !States.TryGetValue(k, out var state) || !state.Lockable)
        )
        {
            Errors[key] = ["This setting cannot be locked here."];
        }

        foreach (var key in ToLock.Intersect(ToUnlock))
            Errors[key] = ["A setting cannot be locked and unlocked at once."];
    }

    private void WriteOver(string key, JsonNode? current)
    {
        var value = Normalized[key];
        var state = States[key];
        if (!state.Editable)
        {
            if (!SettingKeys.Same(value, current))
                Errors.TryAdd(key, [SettingsService.Unchangeable(SettingCatalog.Find(key)!, state, Level)]);
            return;
        }

        if (SettingKeys.Same(value, Inherited[key]) && !Locked.Contains(key))
            Layer.Remove(key);
        else
            Layer[key] = value;
    }

    /// <summary>
    /// The settings in effect still read with <paramref name="value"/> for <paramref name="key"/> alone (its type
    /// fits).
    /// </summary>
    private bool Readable(string key, JsonNode? value)
    {
        var json = new JsonObject();
        foreach (var (k, setting) in Resolved)
            SettingKeys.Set(json, k, setting.Value);
        SettingKeys.Set(json, key, value);
        try
        {
            SettingKeys.FromJson(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
