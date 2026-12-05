namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An indexed file one account counts among its favourites (agents/docs/features/favourites-and-ratings.md): the row is
/// the favourite, there is none otherwise. Each account has its own; the row goes with the file's index row and
/// follows it through moves. Ratings are not here: one per file, for the whole space (<see cref="FileEntry.Rating"/>).
/// </summary>
public sealed class FileMark
{
    /// <summary>The file.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>The account (an id of the accounts' database, which lives elsewhere: no foreign key).</summary>
    public int UserId { get; set; }

    /// <summary>When the account added it to its favourites (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
