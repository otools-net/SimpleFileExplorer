namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A preference of one user, over the defaults of the library (<see cref="Settings.SettingCatalog"/>).
/// </summary>
public sealed class UserSetting
{
    /// <summary>The user whose preference it is.</summary>
    public int UserId { get; set; }

    /// <summary>The setting, as the settings page names it (<c>player.seekSeconds</c>).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The value as JSON.</summary>
    public string Value { get; set; } = string.Empty;
}
