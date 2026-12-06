using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>A search of the file index (<see cref="FileSearchService.SearchAsync"/>): what, where, what page.</summary>
public sealed record SearchAsk
{
    /// <summary>The search, in the library's query language; null or empty: every file.</summary>
    public string? Query { get; init; }

    /// <summary>The folder searched, with everything below it, relative to the library; null or empty: all.</summary>
    public string? Folder { get; init; }

    /// <summary>
    /// Cursor of the previous page (<see cref="SearchResults.Next"/>) for the same sort; null for the first page.
    /// </summary>
    public string? After { get; init; }

    /// <summary>The most results the page holds.</summary>
    public required int Limit { get; init; }

    /// <summary>
    /// <see cref="SortField.Path"/> (the default) groups the results by folder; <see cref="SortField.Name"/> sorts by
    /// file name without extension. Ties are broken by ascending path in both directions, as when browsing.
    /// <see cref="SortField.Duration"/> and <see cref="SortField.Resolution"/> (width × height) list the files whose
    /// value is known first, then the others by path, in both directions.
    /// </summary>
    public ListingOrder Order { get; init; } = new(SortField.Path);

    /// <summary>Where the asker may see files (folder rules); null = everywhere.</summary>
    public PathFilter? Visible { get; init; }

    /// <summary>
    /// The account whose favourites <c>fav:</c> reads; null for nobody's (a visitor).
    /// </summary>
    public int? Account { get; init; }

    /// <summary>The account whose playback <c>watched:</c> reads; null for nobody's (a visitor).</summary>
    public int? PlaybackAccount { get; init; }

    /// <summary><see cref="Account"/> and <see cref="PlaybackAccount"/> together.</summary>
    public SearchAccounts Accounts => new(Account, PlaybackAccount);

    /// <summary>
    /// Only the pictures and videos among the matches (by extension, as <c>type:image</c> and <c>type:video</c>): what
    /// the timeline shows.
    /// </summary>
    public bool PicturesAndVideos { get; init; }
}
