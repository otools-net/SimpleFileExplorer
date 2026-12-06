namespace Otools.Net.Sfe.Core.Search;

/// <summary>What a term of the photo details (<see cref="PhotoFilter"/>) compares.</summary>
public enum PhotoTerm
{
    /// <summary><c>taken:</c>: the date taken (<see cref="Data.FileEntry.TakenAt"/>).</summary>
    Taken,

    /// <summary><c>camera:</c>: the camera's make or model.</summary>
    Camera,

    /// <summary><c>iso:</c>: the sensitivity.</summary>
    Iso,

    /// <summary><c>gps:</c>: whether the file says where it was taken.</summary>
    Gps,
}
