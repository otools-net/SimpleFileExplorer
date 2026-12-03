namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// One thing the exposure check found (<see cref="ExposureCheck"/>); the client words it from its id.
/// </summary>
/// <param name="Id">What was found: one of <see cref="ExposureCheck"/>'s constants
/// (<c>unannounced-proxy</c>…).</param>
/// <param name="Level">How much it matters.</param>
/// <param name="Detail">What it was found on, when there is something to name: the proxy's public address, the
/// spaces open to guests, the year of ffmpeg's source.</param>
/// <param name="Setting">The configuration key that changes it (<c>Sfe:Security:RequireHttps</c>), if one does.</param>
public sealed record ExposureItem(string Id, ExposureLevel Level, string? Detail = null, string? Setting = null);
