namespace Otools.Net.Sfe.Core.Settings.Validation;

/// <summary>
/// The errors of settings being checked, by key (<see cref="SettingsValidation"/>): a key keeps the first message
/// found for it.
/// </summary>
internal sealed class SettingErrors
{
    public Dictionary<string, string[]> All { get; } = [];

    public void Check(bool valid, string key, string message)
    {
        if (!valid && !All.ContainsKey(key))
            All[key] = [message];
    }

    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public void Range(int value, int min, int max, string key, string what) =>
        Check(value >= min && value <= max, key, $"{what} must be between {min} and {max}.");
}
