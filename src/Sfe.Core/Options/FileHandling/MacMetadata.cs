using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <summary>
/// What the network drive does with the files macOS Finder writes beside each file (<c>._name</c>, its resource fork
/// and Finder tags) and in each folder (<c>.DS_Store</c>, the window's layout).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<MacMetadata>))]
public enum MacMetadata
{
    /// <summary>
    /// Taken and thrown away: Finder is told they were written, every other client never sees them, and the library
    /// holds no such clutter. Finder tags and resource forks are lost.
    /// </summary>
    Discard,

    /// <summary>Written and listed as any other file.</summary>
    Keep,
}
