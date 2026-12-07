namespace Otools.Net.Sfe.Core.Files.Playlists;

/// <summary>Where an entry of a playlist points.</summary>
/// <param name="Kind">In the library, outside it, or on the web.</param>
/// <param name="Path">The API path (relative to the library's root, with <c>/</c>) when <see cref="Kind"/> is
/// <see cref="PlaylistTargetKind.Library"/>; null otherwise.</param>
public sealed record PlaylistTarget(PlaylistTargetKind Kind, string? Path)
{
    /// <summary>Not a place in the library.</summary>
    public static readonly PlaylistTarget Outside = new(PlaylistTargetKind.Outside, null);

    /// <summary>A web address.</summary>
    public static readonly PlaylistTarget Web = new(PlaylistTargetKind.Web, null);
}
