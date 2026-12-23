namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// How <see cref="LibraryBrowser.List(FolderPageAsk, ListingOrder?, ListingFilter?)"/> sorts a folder (by name,
/// ascending, unless asked otherwise), or a search its results (<see cref="Search.SearchAsk.Order"/>).
/// </summary>
/// <param name="Field">What it is sorted by.</param>
/// <param name="Descending">Largest, latest or last first.</param>
public sealed record ListingOrder(SortField Field = SortField.Name, bool Descending = false)
{
    /// <summary>By name, ascending.</summary>
    public static ListingOrder Default { get; } = new();
}
