namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>
/// The terms of the query language the search box suggests by name, with the values that are a fixed list. The
/// values read from the index (tags, artists, extensions) are <see cref="SearchSuggestionService"/>'s.
/// </summary>
internal static class SearchTermNames
{
    /// <summary>A term's name (with its colon) and its fixed values (none: anything may follow).</summary>
    public sealed record Term(string Name, params string[] Values);

    private static readonly string[] YesNo = ["yes", "no"];

    /// <summary>In the order they are suggested in, the most used first.</summary>
    public static readonly IReadOnlyList<Term> All =
    [
        new("tag:"),
        new(SearchQuery.TypePrefix, "image", "video", "audio", "other"),
        new(SearchQuery.ExtensionPrefix),
        new(SearchQuery.SizePrefix),
        new(SearchQuery.DurationPrefix),
        new(SearchQuery.WidthPrefix),
        new(SearchQuery.HeightPrefix),
        new(SearchQuery.ResolutionPrefix, "hr", "lr"),
        new(MarkFilter.FavouritePrefix, YesNo),
        new(MarkFilter.RatingPrefix, "5", ">=4", ">=3", "none"),
        new(MarkFilter.WatchedPrefix, YesNo),
        new(MarkFilter.ReadPrefix, YesNo),
        new(PhotoFilter.TakenPrefix),
        new(PhotoFilter.CameraPrefix),
        new(PhotoFilter.IsoPrefix),
        new(PhotoFilter.GpsPrefix, YesNo),
        new(MusicFilter.ArtistPrefix),
        new(MusicFilter.AlbumPrefix),
        new(MusicFilter.GenrePrefix),
        new(MusicFilter.YearPrefix),
        new(HealthFilter.Prefix, "temp", "broken", "badext", "name"),
        new(SearchQuery.Untagged),
    ];

    /// <summary>
    /// The term named <paramref name="prefix"/> (with its colon), in any case; <c>t:</c> is <c>tag:</c>.
    /// </summary>
    public static Term? Of(string prefix) =>
        prefix.Equals("t:", StringComparison.OrdinalIgnoreCase)
            ? All[0]
            : All.FirstOrDefault(t => t.Name.Equals(prefix, StringComparison.OrdinalIgnoreCase));
}
