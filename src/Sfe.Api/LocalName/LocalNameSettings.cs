using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// The settings of the name on the local network: <c>Sfe:LocalName:Enabled</c> (off by default) and
/// <c>Sfe:LocalName:Name</c> (<c>sfe</c>, for <c>sfe.local</c>). Keys of the installation file, read at start; read as
/// words, so a mistyped value counts as off rather than stopping the server.
/// </summary>
public static partial class LocalNameSettings
{
    /// <summary>Whether the name is announced.</summary>
    public const string EnabledKey = "Sfe:LocalName:Enabled";

    /// <summary>The name, without <c>.local</c>.</summary>
    public const string NameKey = "Sfe:LocalName:Name";

    /// <summary>The name when none is set.</summary>
    public const string DefaultName = "sfe";

    /// <summary>The setting is on.</summary>
    public static bool IsEnabled(IConfiguration configuration) =>
        bool.TryParse(configuration[EnabledKey]?.Trim(), out var enabled) && enabled;

    /// <summary>The name configured, lower case; <see cref="DefaultName"/> when none.</summary>
    public static string Name(IConfiguration configuration) =>
        configuration[NameKey]?.Trim() is { Length: > 0 } name ? name.ToLowerInvariant() : DefaultName;

    /// <summary>
    /// <paramref name="name"/> is one DNS label of a host name (RFC 1123): 1 to 63 letters, digits and hyphens, not
    /// starting or ending with a hyphen.
    /// </summary>
    public static bool IsValidName(string name) => Label().IsMatch(name);

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Label();
}
