using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>Settings put in canonical form before they are validated and saved.</summary>
public sealed partial class SettingsService
{
    internal static Dictionary<string, JsonNode?> Normalized(
        Dictionary<string, ResolvedSetting> resolved,
        Func<ResolvedSetting, JsonNode?> pick
    )
    {
        var json = new JsonObject();
        foreach (var (key, setting) in resolved)
            SettingKeys.Set(json, key, pick(setting));
        var settings = SettingKeys.FromJson(json);
        Normalize(settings);
        return SettingKeys.Flatten(SettingKeys.ToJson(settings));
    }

    internal static string Unchangeable(SettingDefinition definition, SettingState state, SettingLevel level) =>
        state.LockedBy switch
        {
            SettingLevel.Environment => "Set by the server's configuration: it cannot be changed here.",
            SettingLevel.Server => "Locked by the server's settings: it cannot be changed here.",
            SettingLevel.Tenant => "Locked by the space's settings: it cannot be changed here.",
            _ when definition.PerLibrary && level == SettingLevel.Server => "Set for each space, in its own settings.",
            _ when level > definition.Scope => definition.Scope == SettingLevel.Server
                ? "A setting of the whole server: only server administrators change it."
                : "A setting of the space: only its administrators change it.",
            _ => "You don't have the right to change this setting.",
        };

    private static void Normalize(EditableSettings settings)
    {
        settings.DataServer = DataServerUrl.Normalize(settings.DataServer);
        settings.PublicAddress = string.IsNullOrWhiteSpace(settings.PublicAddress)
            ? null
            : settings.PublicAddress.Trim();
        settings.Reading.CustomFont = settings.Reading.CustomFont?.Trim() ?? string.Empty;
        settings.Browse.Dashboard = settings.Browse.Dashboard?.Replace(" ", "") ?? string.Empty;
        settings.Player.ExternalName = string.IsNullOrWhiteSpace(settings.Player.ExternalName)
            ? null
            : settings.Player.ExternalName.Trim();
        settings.Player.ExternalUrl = string.IsNullOrWhiteSpace(settings.Player.ExternalUrl)
            ? null
            : settings.Player.ExternalUrl.Trim();
        settings.Scan.IgnoredDirectories = Names(settings.Scan.IgnoredDirectories);
        settings.Scan.IgnoredFiles = Names(settings.Scan.IgnoredFiles);
        settings.FileTypes.Images = Extensions(settings.FileTypes.Images);
        settings.FileTypes.Videos = Extensions(settings.FileTypes.Videos);
        settings.FileTypes.Audio = Extensions(settings.FileTypes.Audio);
        settings.FileTypes.Text = Extensions(settings.FileTypes.Text);
        settings.Scan.ExcludedFolders = Folders(settings.Scan.ExcludedFolders);
        settings.Trickplay.Folders = Folders(settings.Trickplay.Folders);
        settings.Trickplay.ExcludedFolders = Folders(settings.Trickplay.ExcludedFolders);
        settings.Thumbnails.ExcludedFolders = Folders(settings.Thumbnails.ExcludedFolders);
        settings.KeepAlive.Folders = Folders(settings.KeepAlive.Folders);
        settings.Connections.Normalize();
        settings.Mail.Normalize();
        settings.SingleSignOn.Normalize();
        settings.ProxySignIn.Normalize();
        settings.Branding.Normalize();
        settings.Editor.OutputFolder = string.IsNullOrWhiteSpace(settings.Editor.OutputFolder)
            ? null
            : LibraryPaths.NormalizeRelative(settings.Editor.OutputFolder.Trim())
                ?? settings.Editor.OutputFolder.Trim();

        static List<string> Names(IEnumerable<string>? names) =>
            (names ?? [])
                .Select(n => n?.Trim())
                .OfType<string>()
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        // Kept as typed when invalid, so that the error shows next to the value.
        static List<string> Folders(IEnumerable<string>? folders) =>
            Names(folders)
                .Select(f => LibraryPaths.NormalizeRelative(f) ?? f)
                .Where(f => f.Length > 0)
                .Distinct(LibraryPaths.PathComparer)
                .ToList();

        static List<string> Extensions(IEnumerable<string>? extensions) =>
            Names((extensions ?? []).Select(e => e?.Trim().TrimStart('.').ToLowerInvariant() ?? string.Empty));
    }
}
