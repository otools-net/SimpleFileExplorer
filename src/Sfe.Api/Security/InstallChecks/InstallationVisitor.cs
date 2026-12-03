namespace Otools.Net.Sfe.Api.Security.InstallChecks;

/// <summary>
/// Whether the visitor may use the installation page (<see cref="InstallationAccess.CheckVisitorAsync"/>).
/// </summary>
public enum InstallationVisitor
{
    /// <summary>The visitor may use it.</summary>
    Allowed,

    /// <summary>An administrator exists and the visitor isn't signed in.</summary>
    NotSignedIn,

    /// <summary>The visitor isn't a server administrator.</summary>
    NotServerAdmin,
}
