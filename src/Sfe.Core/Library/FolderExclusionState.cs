using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// For each kind, the listed folder (root-relative) a folder is excluded through: itself or the nearest of its
/// ancestors on the list; null when not excluded.
/// </summary>
public sealed record FolderExclusionState(string? Scan, string? Trickplay, string? Thumbnails)
{
    /// <summary>Excluded from nothing.</summary>
    public static readonly FolderExclusionState None = new(null, null, null);

    /// <summary>The folder is excluded from nothing.</summary>
    [JsonIgnore]
    public bool IsNone => Scan is null && Trickplay is null && Thumbnails is null;

    /// <summary>The listed folder the folder is excluded through for <paramref name="kind"/>; null when
    /// none.</summary>
    public string? Of(ExclusionKind kind) =>
        kind switch
        {
            ExclusionKind.Scan => Scan,
            ExclusionKind.Trickplay => Trickplay,
            _ => Thumbnails,
        };
}
