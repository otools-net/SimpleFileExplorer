namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What one account thinks of an indexed file: a favourite, a rating, or both (agents/docs/features/favourites-and-
/// ratings.md). Each account has its own; the row goes with the file's index row and follows it through moves.
/// </summary>
public sealed class FileMark
{
    /// <summary>The highest rating.</summary>
    public const int MaxRating = 5;

    /// <summary>The file.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>The account (an id of the accounts' database, which lives elsewhere: no foreign key).</summary>
    public int UserId { get; set; }

    /// <summary>The account counts the file among its favourites.</summary>
    public bool Favourite { get; set; }

    /// <summary>From 1 to <see cref="MaxRating"/> stars; null when the account didn't rate it.</summary>
    public int? Rating { get; set; }

    /// <summary>When the account last changed it (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
