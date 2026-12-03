namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>
/// Which settings a save writes: a level, with the library of the tenant level and the user of the user level.
/// </summary>
/// <param name="Level">The level written.</param>
/// <param name="TenantId">The library (tenant and user levels); null = the services' own, else the first.</param>
/// <param name="UserId">The user (user level).</param>
internal readonly record struct SettingScope(SettingLevel Level, int? TenantId, int? UserId);
