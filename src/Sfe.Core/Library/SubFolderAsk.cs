namespace Otools.Net.Sfe.Core.Library;

/// <summary>A page of a folder's sub-folders asked for (<see cref="LibraryBrowser.SubFolders"/>).</summary>
/// <param name="Path">The folder, relative to the library root; null or empty for the root.</param>
/// <param name="After">The name the page starts after (the previous page's <c>Next</c>); null for the first
/// page.</param>
/// <param name="Limit">How many sub-folders the page holds at most.</param>
/// <param name="Filter">What folder rules leave out of the folder.</param>
/// <param name="FilterOf">What folder rules leave out of a sub-folder (root-relative path), to tell whether it holds
/// folders the asker sees; null when nothing is left out anywhere.</param>
public sealed record SubFolderAsk(
    string? Path,
    string? After,
    int Limit,
    ListingFilter? Filter = null,
    Func<string, ListingFilter?>? FilterOf = null
);
