using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>One alternative of a search (the terms between two commas): a file matches when it matches every term.
/// </summary>
/// <param name="Include">Texts the name (or the path, see <see cref="SearchQuery.MatchFullPath"/>) must
/// contain.</param>
/// <param name="Exclude">Texts it must not contain (<c>-term</c>).</param>
/// <param name="Sizes">Size terms (<c>s:</c>).</param>
/// <param name="Extensions">Extensions (<c>e:</c>), alternatives.</param>
/// <param name="Tags">Tag terms (<c>t:</c>, <c>tag:</c>, <c>special:untagged</c>).</param>
/// <param name="Dimensions">Width, height and resolution terms (<c>w:</c>, <c>h:</c>, <c>r:</c>).</param>
/// <param name="ExcludedFilters"> One group per negated size, extension, resolution, duration or type term (<c>-s:</c>,
/// <c>-e:</c>, <c>-w:</c>, <c>-h:</c>,
/// <c>-r:</c>, <c>-d:</c>, <c>-type:</c>): files matching it are left out.
/// </param>
/// <param name="Levels">High or low resolution terms (<c>r:hr</c>, <c>r:lr</c>).</param>
/// <param name="Kinds">Kinds of file (<c>type:</c>), alternatives; <see cref="ItemKind.File"/> = none of the media
/// kinds.</param>
/// <param name="Durations">Duration terms (<c>d:</c>).</param>
public sealed record SearchGroup(
    IReadOnlyList<string> Include,
    IReadOnlyList<string> Exclude,
    IReadOnlyList<SizeFilter> Sizes,
    IReadOnlyList<string> Extensions,
    IReadOnlyList<TagFilter> Tags,
    IReadOnlyList<DimensionFilter> Dimensions,
    IReadOnlyList<SearchGroup> ExcludedFilters,
    IReadOnlyList<DurationFilter> Durations,
    IReadOnlyList<ResolutionLevel> Levels,
    IReadOnlyList<ItemKind> Kinds
)
{
    /// <summary>Terms of the searching account's favourites and ratings (<c>fav:</c>, <c>rating:</c>).</summary>
    public IReadOnlyList<MarkFilter> Marks { get; init; } = [];

    /// <summary>Terms of the library's health (<c>health:</c>).</summary>
    public IReadOnlyList<HealthFilter> Health { get; init; } = [];

    /// <summary>Terms of the photo details (<c>taken:</c>, <c>camera:</c>, <c>iso:</c>, <c>gps:</c>).</summary>
    public IReadOnlyList<PhotoFilter> Photos { get; init; } = [];

    /// <summary>Terms of the music tags (<c>artist:</c>, <c>album:</c>, <c>genre:</c>, <c>year:</c>).</summary>
    public IReadOnlyList<MusicFilter> Music { get; init; } = [];

    /// <summary>Terms of the files' descriptions (<c>desc:</c>).</summary>
    public IReadOnlyList<NoteFilter> Notes { get; init; } = [];

    /// <summary>The group has no term.</summary>
    public bool IsEmpty =>
        Include.Count == 0
        && Exclude.Count == 0
        && Sizes.Count == 0
        && Extensions.Count == 0
        && Tags.Count == 0
        && Dimensions.Count == 0
        && ExcludedFilters.Count == 0
        && Durations.Count == 0
        && Levels.Count == 0
        && Kinds.Count == 0
        && Marks.Count == 0
        && Health.Count == 0
        && Photos.Count == 0
        && Music.Count == 0
        && Notes.Count == 0;
}
