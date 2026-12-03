namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>How much an item of the exposure check (<see cref="ExposureCheck"/>) matters.</summary>
public enum ExposureLevel
{
    /// <summary>Visitors of the internet are less protected than the server's owner thinks: to fix.</summary>
    Warning,

    /// <summary>A choice that is fine at home and worth a second look on a server for others.</summary>
    Notice,
}
