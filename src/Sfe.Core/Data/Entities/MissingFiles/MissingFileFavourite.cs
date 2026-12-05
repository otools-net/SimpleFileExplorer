namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account that had a missing file among its favourites (<see cref="FileMark"/>), given back when it is relinked.
/// </summary>
public sealed class MissingFileFavourite
{
    /// <summary>The missing file.</summary>
    public int MissingFileId { get; set; }

    /// <summary>The missing file.</summary>
    public MissingFile? MissingFile { get; set; }

    /// <summary>The account (an id of the accounts' database: no foreign key).</summary>
    public int UserId { get; set; }
}
