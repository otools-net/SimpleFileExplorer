using Otools.Net.Sfe.Api.Maintenance;

namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>The setup code, to open the installation page.</summary>
/// <param name="Code">The code.</param>
public sealed record InstallationCheck(string? Code);

/// <summary>The installation page opened.</summary>
/// <param name="Token">Sent back in the <c>X-SFE-Installation</c> header by the other installation routes, for an
/// hour.</param>
/// <param name="Settings">The installation settings now.</param>
public sealed record InstallationGrant(string Token, InstallationView Settings);

/// <summary>The installation settings saved.</summary>
/// <param name="Settings">The settings now.</param>
/// <param name="RestartRequired">The new listening address applies once SFE is started again.</param>
public sealed record InstallationSaved(InstallationView Settings, bool RestartRequired);

/// <summary>A folder of the server to pick.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Path">Full path of a folder on the server.</param>
public sealed record ServerFolder(string Name, string Path);

/// <summary>The folders of the server to pick from.</summary>
/// <param name="Path">The folder listed; null for the top (drives, or <c>/</c>).</param>
/// <param name="Parent">Its parent; null at the top of a drive.</param>
/// <param name="Folders">The sub-folders of <paramref name="Path"/>, or the drives at the top.</param>
/// <param name="Places">At the top: the home folder, the current library folder and the usual media folders.</param>
/// <param name="Truncated">More sub-folders than <see cref="InstallationEndpoints.MaxFolders"/>: only the first ones
/// are listed.</param>
public sealed record ServerFolders(
    string? Path,
    string? Parent,
    IReadOnlyList<ServerFolder> Folders,
    IReadOnlyList<ServerFolder> Places,
    bool Truncated
);
