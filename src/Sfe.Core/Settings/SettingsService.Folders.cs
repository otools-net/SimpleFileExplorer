using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>The library's settings naming folders: exclusions, and folders renamed or moved.</summary>
public sealed partial class SettingsService
{
    /// <summary>
    /// Adds a library folder to <see cref="ScanOptions.ExcludedFolders"/> (saved like the other settings, for the
    /// library).
    /// </summary>
    public Task ExcludeFolderAsync(
        string relativePath,
        int? tenantId = null,
        CancellationToken cancellationToken = default
    ) =>
        SetExclusionsAsync(
            relativePath,
            new Dictionary<ExclusionKind, bool> { [ExclusionKind.Scan] = true },
            tenantId,
            cancellationToken
        );

    /// <summary>
    /// Puts a library folder (root-relative, canonical) on the folder lists of <paramref name="changes"/> (true) or
    /// takes it off (false): <see cref="FolderExclusions"/>. Saved for the library, keeping each row's lock; the
    /// lists not named are left alone.
    /// </summary>
    /// <returns>The keys changed.</returns>
    public async Task<IReadOnlyList<string>> SetExclusionsAsync(
        string relativePath,
        IReadOnlyDictionary<ExclusionKind, bool> changes,
        int? tenantId = null,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null)
        {
            var settings = EditableSettings.From(options.CurrentValue);
            var changed = SetExclusions(settings, relativePath, changes);
            if (changed.Count > 0)
            {
                Normalize(settings);
                await store.SaveAsync(settings, cancellationToken);
            }
            return changed;
        }

        var tenant = Tenant(tenantId) ?? throw new InvalidOperationException("No library yet.");
        var sources = await layers.LoadAsync(tenant, null, cancellationToken);
        var current = SettingLayers.ToSettings(SettingLayers.Resolve(sources, SettingLevel.Tenant));
        var keys = SetExclusions(current, relativePath, changes);
        if (keys.Count == 0)
            return keys;

        Normalize(current);
        var values = SettingKeys.Flatten(SettingKeys.ToJson(current));
        var rows = sources.Tenant.ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal);
        foreach (var key in keys)
            rows[key] = new StoredSetting(values[key], rows.GetValueOrDefault(key)?.Locked ?? false);
        await layers.Rows.SaveTenantAsync(tenant, rows, cancellationToken);
        return keys;
    }

    /// <returns>The keys of the settings changed.</returns>
    private static List<string> SetExclusions(
        EditableSettings settings,
        string relativePath,
        IReadOnlyDictionary<ExclusionKind, bool> changes
    )
    {
        var changed = new List<string>();
        foreach (var (kind, excluded) in changes)
        {
            var list = FolderExclusions.List(settings, kind);
            var present = list.Contains(relativePath, LibraryPaths.PathComparer);
            if (present == excluded)
                continue;
            if (excluded)
            {
                list.Add(relativePath);
            }
            else
            {
                list.RemoveAll(f =>
                    LibraryPaths.PathComparer.Equals(LibraryPaths.NormalizeRelative(f) ?? f, relativePath)
                );
            }

            changed.Add(FolderExclusions.Key(kind));
        }
        return changed;
    }

    /// <summary>
    /// The library's settings naming folders (<see cref="SettingCatalog"/>'s per-library keys: excluded folders,
    /// trickplay folders, the editor's folder) follow the folder <paramref name="from"/>, renamed or moved to
    /// <paramref name="to"/> (root-relative, canonical), with what is below it. Saved for the library, like
    /// <see cref="ExcludeFolderAsync"/>.
    /// </summary>
    /// <returns>The keys changed.</returns>
    public async Task<IReadOnlyList<string>> MoveFolderPathsAsync(
        string from,
        string to,
        int? tenantId = null,
        CancellationToken cancellationToken = default
    )
    {
        if (layers is null)
        {
            var settings = EditableSettings.From(options.CurrentValue);
            var changed = MoveFolderPaths(settings, from, to);
            if (changed.Count > 0)
            {
                Normalize(settings);
                await store.SaveAsync(settings, cancellationToken);
            }
            return changed;
        }

        var tenant = Tenant(tenantId);
        if (tenant is null)
            return [];
        var sources = await layers.LoadAsync(tenant, null, cancellationToken);
        var current = SettingLayers.ToSettings(SettingLayers.Resolve(sources, SettingLevel.Tenant));
        var keys = MoveFolderPaths(current, from, to);
        if (keys.Count == 0)
            return keys;

        Normalize(current);
        var values = SettingKeys.Flatten(SettingKeys.ToJson(current));
        var rows = sources.Tenant.ToDictionary(r => r.Key, r => r.Value, StringComparer.Ordinal);
        foreach (var key in keys)
            rows[key] = new StoredSetting(values[key], rows.GetValueOrDefault(key)?.Locked ?? false);
        await layers.Rows.SaveTenantAsync(tenant.Value, rows, cancellationToken);
        return keys;
    }

    /// <returns>The keys of the settings changed.</returns>
    private static List<string> MoveFolderPaths(EditableSettings settings, string from, string to)
    {
        var changed = new List<string>();
        if (Moved(settings.Scan.ExcludedFolders) is { } excluded)
        {
            settings.Scan.ExcludedFolders = excluded;
            changed.Add("scan.excludedFolders");
        }
        if (Moved(settings.Trickplay.Folders) is { } trickplay)
        {
            settings.Trickplay.Folders = trickplay;
            changed.Add("trickplay.folders");
        }
        if (Moved(settings.Trickplay.ExcludedFolders) is { } noTrickplay)
        {
            settings.Trickplay.ExcludedFolders = noTrickplay;
            changed.Add("trickplay.excludedFolders");
        }
        if (Moved(settings.Thumbnails.ExcludedFolders) is { } noThumbnails)
        {
            settings.Thumbnails.ExcludedFolders = noThumbnails;
            changed.Add("thumbnails.excludedFolders");
        }
        if (Moved(settings.KeepAlive.Folders) is { } keepAlive)
        {
            settings.KeepAlive.Folders = keepAlive;
            changed.Add("keepAlive.folders");
        }
        if (settings.Editor.OutputFolder is { } output && Move(output) is { } moved)
        {
            settings.Editor.OutputFolder = moved;
            changed.Add("editor.outputFolder");
        }
        return changed;

        List<string>? Moved(List<string> folders)
        {
            var result = folders.Select(f => Move(f) ?? f).ToList();
            return result.SequenceEqual(folders, StringComparer.Ordinal) ? null : result;
        }

        // The new path of a folder at or below `from`; null for the others.
        string? Move(string folder) =>
            LibraryPaths.NormalizeRelative(folder) is { Length: > 0 } path && FolderPolicy.IsSameOrBelow(path, from)
                ? to + path[from.Length..]
                : null;
    }
}
