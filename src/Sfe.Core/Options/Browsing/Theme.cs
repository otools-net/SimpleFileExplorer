using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.Browsing;

/// <summary>
/// Colors of the web client. Written as a name in the settings file too (it is serialized without the API's enum
/// converter), so that the file stays readable and editable by hand.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Theme>))]
public enum Theme
{
    /// <summary>Follows the light or dark mode of the device.</summary>
    System,

    /// <summary>Always dark.</summary>
    Dark,

    /// <summary>Always light.</summary>
    Light,
}
