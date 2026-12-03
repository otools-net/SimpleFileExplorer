namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>How the server runs, so that the setup page shows how to give it a setup code there first.</summary>
public enum HostingKind
{
    /// <summary>A Windows service.</summary>
    WindowsService,

    /// <summary>A systemd service (Linux).</summary>
    Systemd,

    /// <summary>Under IIS.</summary>
    Iis,

    /// <summary>A Docker container.</summary>
    Docker,

    /// <summary>An AppImage (Linux).</summary>
    AppImage,

    /// <summary>The portable build, started by hand.</summary>
    Portable,

    /// <summary>Anything else, or not told.</summary>
    Other,
}

/// <summary>What the setup page needs to know.</summary>
/// <param name="Required">No administrator yet: only the setup page works.</param>
/// <param name="Available">The setup page can be used.</param>
/// <param name="CodeConfigured">The server has a setup code long enough.</param>
/// <param name="CodeTooShort">The setup code configured is shorter than <paramref name="MinimumCodeLength"/>.</param>
/// <param name="Recover"><c>Sfe:Setup:Recover</c> is on: the setup restores an administrator.</param>
/// <param name="MinimumCodeLength">The shortest setup code taken.</param>
/// <param name="MinimumPasswordLength">The shortest password an administrator may have.</param>
/// <param name="LibraryName">The first library's name.</param>
/// <param name="Hosting">How the server runs (the setup page explains how to set the code for it).</param>
/// <param name="CodeGenerated">The code is the one the server made itself: shown in its console and kept in
/// <paramref name="CodeFile"/>.</param>
/// <param name="CodeFile">The file the code the server made is kept in; null otherwise.</param>
/// <param name="CodeRequired">
/// The setup asks this visitor for the code; false for a new install set up from the server's own computer
/// (<c>Sfe:Setup:LocalWithoutCode</c>): the setup and installation routes then take no code.
/// </param>
public sealed record SetupInfo(
    bool Required,
    bool Available,
    bool CodeConfigured,
    bool CodeTooShort,
    bool Recover,
    int MinimumCodeLength,
    int MinimumPasswordLength,
    string LibraryName,
    HostingKind Hosting,
    bool CodeGenerated = false,
    string? CodeFile = null,
    bool CodeRequired = true
);
