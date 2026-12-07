namespace Otools.Net.Sfe.Core.Files.Playlists;

/// <summary>Where an entry of a playlist points.</summary>
public enum PlaylistTargetKind
{
    /// <summary>A place in the library (the file may still be missing).</summary>
    Library,

    /// <summary>A path outside the library, or one that can't be a path: never opened.</summary>
    Outside,

    /// <summary>A web address (<c>http://</c>, <c>https://</c>…): SFE plays nothing from the network.</summary>
    Web,
}
