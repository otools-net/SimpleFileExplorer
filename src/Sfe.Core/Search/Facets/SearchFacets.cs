namespace Otools.Net.Sfe.Core.Search.Facets;

/// <summary>
/// The files of a search counted by kind, extension, year taken and tag (<see cref="SearchFacetService"/>), most
/// first (years: newest first). Counted only when the search finds at most
/// <see cref="SearchFacetService.MaxFiles"/> files, and in <see cref="SearchFacetService.Timeout"/>.
/// </summary>
/// <param name="Total">The files found, up to <see cref="SearchFacetService.MaxFiles"/> + 1.</param>
/// <param name="TooMany">More than <see cref="SearchFacetService.MaxFiles"/> files: nothing else counted.</param>
/// <param name="TimedOut">The counts took too long: nothing counted.</param>
/// <param name="Kinds">Pictures, videos, audio, other files (<c>type:</c>).</param>
/// <param name="Extensions">The most found extensions (<c>e:</c>).</param>
/// <param name="Years">The years the pictures and videos were taken (<c>taken:</c>).</param>
/// <param name="Tags">The most found tags, set on the files themselves (<c>t:</c>).</param>
public sealed record SearchFacets(
    int Total,
    bool TooMany,
    bool TimedOut,
    IReadOnlyList<FacetCount> Kinds,
    IReadOnlyList<FacetCount> Extensions,
    IReadOnlyList<FacetCount> Years,
    IReadOnlyList<FacetCount> Tags
);
