using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>
/// The names of a folder's sub-folders in <see cref="Order"/>, as read at <see cref="Version"/> (the folder's last
/// write time), and the pages of them that folder rules leave (<see cref="LibraryBrowser.SubFolders"/>).
/// </summary>
internal sealed class FolderNames(string fullPath, bool showHidden, DateTime version, string[] names)
{
    /// <summary>
    /// The tree's order: numbers by value and case aside (<see cref="NaturalComparer"/>), then ordinal, so that two
    /// names never tie and a page can start after a name.
    /// </summary>
    public static readonly IComparer<string> Order = Comparer<string>.Create(
        (x, y) =>
            NaturalComparer.Instance.Compare(x, y) is var natural and not 0 ? natural : string.CompareOrdinal(x, y)
    );

    private Dictionary<string, string>? _byName;

    /// <summary>The folder.</summary>
    public string FullPath => fullPath;

    /// <summary>Hidden items were listed.</summary>
    public bool ShowHidden => showHidden;

    /// <summary>The folder's last write time when they were read.</summary>
    public DateTime Version => version;

    /// <summary>
    /// Each name as the file system spells it, found as the host compares names (folder rules' names).
    /// </summary>
    private Dictionary<string, string> ByName =>
        _byName ??= names.DistinctBy(n => n, LibraryPaths.PathComparer).ToDictionary(n => n, LibraryPaths.PathComparer);

    /// <summary>
    /// The names after <paramref name="after"/> (from the first when null) that <paramref name="filter"/> shows, at
    /// most <paramref name="limit"/>; how many it shows in all; whether more follow the page.
    /// </summary>
    /// <remarks>Costs the page and the names the filter names, never the whole folder.</remarks>
    public (List<string> Page, int Total, bool More) Page(ListingFilter? filter, string? after, int limit)
    {
        if (filter?.Only is { } only)
            return PageOfOnly(filter, only, after, limit);

        var hidden = filter is null ? [] : filter.Hidden.Where(ByName.ContainsKey).ToHashSet(LibraryPaths.PathComparer);
        var page = new List<string>(Math.Min(limit, names.Length));
        var index = StartAfter(names, after);
        for (; index < names.Length && page.Count < limit; index++)
        {
            if (!hidden.Contains(names[index]))
                page.Add(names[index]);
        }
        // Past the page, only hidden names can come before the next shown one.
        while (index < names.Length && hidden.Contains(names[index]))
            index++;
        return (page, names.Length - hidden.Count, index < names.Length);
    }

    /// <summary>A page of a folder shown only to lead to what is below it: the few names the filter keeps.</summary>
    private (List<string> Page, int Total, bool More) PageOfOnly(
        ListingFilter filter,
        IReadOnlySet<string> only,
        string? after,
        int limit
    )
    {
        var shown = only.Where(name => !filter.Hidden.Contains(name))
            .Select(name => ByName.GetValueOrDefault(name))
            .OfType<string>()
            .Distinct()
            .Order(Order)
            .ToArray();
        var start = StartAfter(shown, after);
        var page = shown.Skip(start).Take(limit).ToList();
        return (page, shown.Length, start + page.Count < shown.Length);
    }

    /// <summary>Where the names after <paramref name="after"/> start in <paramref name="sorted"/>.</summary>
    private static int StartAfter(string[] sorted, string? after)
    {
        if (after is null)
            return 0;
        var index = Array.BinarySearch(sorted, after, Order);
        return index >= 0 ? index + 1 : ~index;
    }
}
