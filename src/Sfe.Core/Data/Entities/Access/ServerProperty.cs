namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A fact about the install as a whole, by key: <see cref="VersionKey"/> is the version of SFE that last set up or
/// updated the databases and settings, which tells a newer version that it has to update them first.
/// </summary>
public sealed class ServerProperty
{
    /// <summary>The key of the version of SFE that last set up or updated the install.</summary>
    public const string VersionKey = "Version";

    /// <summary>When <see cref="VersionKey"/> was last written (round-trip UTC).</summary>
    public const string UpdatedKey = "VersionUpdated";

    /// <summary>The fact's name (<see cref="VersionKey"/>, <see cref="UpdatedKey"/>).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Its value, as text.</summary>
    public string Value { get; set; } = string.Empty;
}
