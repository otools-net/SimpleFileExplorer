namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account that had a file of the trash among its favourites (<see cref="FileMark"/>), given back by a restore.
/// </summary>
public sealed class TrashFavourite
{
    /// <summary>The row's id.</summary>
    public int Id { get; set; }

    /// <summary>The trash entry.</summary>
    public int TrashEntryId { get; set; }

    /// <summary>The trash entry.</summary>
    public TrashEntry? Entry { get; set; }

    /// <summary>The file, relative to the trashed item ('/' separated); empty for the trashed file itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The account (an id of the accounts' database: no foreign key).</summary>
    public int UserId { get; set; }
}
