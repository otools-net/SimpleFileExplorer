using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Library;

/// <summary>The sorted listings <see cref="LibraryBrowser"/> keeps for the next pages of a folder.</summary>
public sealed partial class LibraryBrowser
{
    private sealed record ListingKey(string FullPath, SortField Sort, bool Descending, bool ShowHidden);

    /// <param name="Key">The folder and the order it was listed in.</param>
    /// <param name="Version">Last write time of the folder: it changes when an entry is added, removed or
    /// renamed.</param>
    /// <param name="Items">The folder's entries, sorted.</param>
    /// <param name="DirectoryCount">How many of them are folders.</param>
    private sealed record CachedListing(ListingKey Key, DateTime Version, List<LibraryItem> Items, int DirectoryCount)
    {
        /// <summary>Name filters whose matches are kept with the listing, the last ones typed.</summary>
        private const int KeptMatches = 4;

        private readonly Lock _matchesGate = new();
        private readonly List<(string Text, CachedListing Matches)> _matches = [];
        private Dictionary<string, int>? _positions;

        /// <summary>
        /// Where each name is in <see cref="Items"/>: built once, for the listings that folder rules filter.
        /// </summary>
        public Dictionary<string, int> Positions =>
            _positions ??= Items
                .Select((item, index) => (item.Name, index))
                .DistinctBy(e => e.Name, LibraryPaths.PathComparer)
                .ToDictionary(e => e.Name, e => e.index, LibraryPaths.PathComparer);

        /// <summary>
        /// The entries whose name <paramref name="names"/> matches, in the same order, as a listing of its own (its
        /// pages, counts and folder rules work as on the whole folder). Kept for the next pages.
        /// </summary>
        public CachedListing Matching(NameFilter names)
        {
            lock (_matchesGate)
            {
                if (_matches.FindIndex(m => m.Text == names.Text) is var index and >= 0)
                    return _matches[index].Matches;
            }

            var items = Items.Where(i => names.Matches(i.Name)).ToList();
            // Not `with`: a copy would share this one's positions and matches.
            var matches = new CachedListing(Key, Version, items, items.Count(i => i.Kind == ItemKind.Directory));
            lock (_matchesGate)
            {
                _matches.RemoveAll(m => m.Text == names.Text);
                _matches.Add((names.Text, matches));
                if (_matches.Count > KeptMatches)
                    _matches.RemoveAt(0);
            }
            return matches;
        }
    }
}
