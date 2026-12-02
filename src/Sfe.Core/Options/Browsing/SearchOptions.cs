namespace Otools.Net.Sfe.Core.Options.Browsing;

/// <summary>Search: the pages of results, the explanation of a search and the history kept.</summary>
public sealed class SearchOptions
{
    /// <summary>Results on a page when the web client doesn't ask for another number.</summary>
    public int DefaultPageSize { get; set; } = 120;

    /// <summary>The most results a page may hold, whatever the web client asks.</summary>
    public int MaxPageSize { get; set; } = 1000;

    /// <summary>
    /// The web client offers to put the typed query into words (button in the search box). Only a client feature:
    /// off hides the button for everyone using the library.
    /// </summary>
    public bool Explain { get; set; } = true;

    /// <summary>
    /// Searches each browser remembers and suggests again as the box is typed in, newest first; 0 = none (nothing
    /// is suggested or recorded). Kept by each browser (visitors without an account have no other place), so the server
    /// only sends the number.
    /// </summary>
    public int HistorySize { get; set; } = 10;
}
