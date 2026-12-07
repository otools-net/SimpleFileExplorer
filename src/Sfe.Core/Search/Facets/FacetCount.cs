namespace Otools.Net.Sfe.Core.Search.Facets;

/// <summary>How many files of a search have one value (<see cref="SearchFacets"/>).</summary>
/// <param name="Value">The value: <c>image</c>, <c>jpg</c>, <c>2024</c>, a tag's name.</param>
/// <param name="Term">The term that keeps only these files: <c>type:image</c>, <c>e:jpg</c>, <c>taken:2024</c>.</param>
/// <param name="Count">How many files of the search have it.</param>
public sealed record FacetCount(string Value, string Term, int Count);
