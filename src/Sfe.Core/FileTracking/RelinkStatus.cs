namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// How a relinking went
/// (<see cref="RelinkService.RelinkAsync(int, string?, CancellationToken, Access.FolderPolicies.PathFilter?)"/>).
/// </summary>
public enum RelinkStatus
{
    /// <summary>The file got the missing file's tags; the missing file is forgotten.</summary>
    Relinked,

    /// <summary>No missing file of that id (or not one the asker may see).</summary>
    NotFound,

    /// <summary>The path chosen is not a file of the library.</summary>
    InvalidPath,
}
