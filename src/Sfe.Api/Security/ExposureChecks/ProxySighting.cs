namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// A request seen through a reverse proxy that doesn't say it is one (<see cref="UnannouncedProxy"/>).
/// </summary>
/// <param name="Page">The public address of the app (scheme, host, port), as the browser named it.</param>
/// <param name="At">When it was first seen.</param>
public sealed record ProxySighting(string Page, DateTimeOffset At);
