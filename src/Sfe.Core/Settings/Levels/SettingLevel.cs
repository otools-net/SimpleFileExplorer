namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>
/// Where a setting's value comes from, from the most general to the most specific: the configuration (files,
/// environment variables), the server's settings page (<c>settings.json</c>), a library, a user. A level's value wins
/// over those above unless one of them locked the setting.
/// </summary>
public enum SettingLevel
{
    /// <summary>The configuration: files and environment variables.</summary>
    Environment,

    /// <summary>The server settings page (<c>settings.json</c>).</summary>
    Server,

    /// <summary>A library.</summary>
    Tenant,

    /// <summary>A user's preferences.</summary>
    User,
}
