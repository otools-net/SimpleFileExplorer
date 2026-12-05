using Otools.Net.Sfe.Api.LocalName;

namespace Otools.Net.Sfe.Api.Maintenance;

/// <summary>The name on the local network, as the installation page shows it.</summary>
/// <param name="Enabled"><c>Sfe:LocalName:Enabled</c>: <c>True</c> announces the name (read at start).</param>
/// <param name="Name"><c>Sfe:LocalName:Name</c>, without <c>.local</c>; a null value = <c>sfe</c>.</param>
/// <param name="State">What the announcer does since the start, or why it doesn't announce.</param>
public sealed record LocalNameView(InstallationField Enabled, InstallationField Name, LocalNameState State);
