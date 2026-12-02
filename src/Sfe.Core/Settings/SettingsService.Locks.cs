using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>Locks of a level: settings the levels below can't change.</summary>
public sealed partial class SettingsService
{
    /// <summary>
    /// Locks <paramref name="keys"/> at a level (the levels below cannot change them) and unlocks the others it may
    /// lock. A newly locked setting keeps the value in effect.
    /// </summary>
    public async Task<(SettingsView? View, Dictionary<string, string[]>? Errors)> SaveLocksAsync(
        SettingLevel level,
        int? tenantId,
        IReadOnlyCollection<string> keys,
        Func<SettingDefinition, bool>? canChange,
        CancellationToken cancellationToken = default
    )
    {
        if (level is not (SettingLevel.Server or SettingLevel.Tenant))
            throw new InvalidOperationException("Only the server and library levels lock settings.");

        var sources =
            level == SettingLevel.Server
                ? ServerSources()
                : await layers.LoadAsync(Tenant(tenantId), null, cancellationToken);
        var resolved = SettingLayers.Resolve(sources, level);
        var states = SettingLayers.States(resolved, level, canChange);
        var wanted = keys.ToHashSet(StringComparer.Ordinal);
        var errors = new Dictionary<string, string[]>();
        foreach (
            var key in wanted.Where(k => !states.TryGetValue(k, out var state) || !state.Lockable && !state.Locked)
        )
        {
            errors[key] = ["This setting cannot be locked here."];
        }

        if (errors.Count > 0)
            return (null, errors);

        // Locks the person may not change stay as they are.
        var locked = states
            .Where(s => s.Value.Lockable ? wanted.Contains(s.Key) : s.Value.Locked)
            .Select(s => s.Key)
            .ToHashSet(StringComparer.Ordinal);
        if (level == SettingLevel.Server)
        {
            await store.SaveLayerAsync(store.Values, locked, cancellationToken);
            layers.NotifyChanged();
        }
        else
        {
            var tenant = Tenant(tenantId) ?? throw new InvalidOperationException("No library yet.");
            var rows = sources.Tenant.ToDictionary(
                r => r.Key,
                r => r.Value with { Locked = locked.Contains(r.Key) },
                StringComparer.Ordinal
            );
            foreach (var key in locked.Where(k => !rows.ContainsKey(k)))
                rows[key] = new StoredSetting(resolved[key].Value, true);
            // An unlocked setting with the inherited value needs no row any more.
            foreach (
                var key in rows.Where(r =>
                        !r.Value.Locked && SettingKeys.Same(r.Value.Value, resolved[r.Key].Inherited)
                    )
                    .Select(r => r.Key)
                    .ToList()
            )
            {
                rows.Remove(key);
            }

            await layers.Rows.SaveTenantAsync(tenant, rows, cancellationToken);
        }

        return (await GetAsync(level, tenantId, null, canChange, cancellationToken), null);
    }
}
