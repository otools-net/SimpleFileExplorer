using System.Linq.Expressions;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// What the search reads of a file of an index, by the same names on the library's files
/// (<see cref="Data.FileEntry"/>) and on a connection's (<see cref="Data.RemoteFile"/>): one predicate builder
/// (<see cref="SearchPredicateBuilder"/>) and one key paging (<see cref="SearchPages"/>) serve both. Every member is
/// a mapped column, so that EF Core translates it through the generic type.
/// </summary>
/// <typeparam name="TSelf">The entity.</typeparam>
public interface ISearchableFile<TSelf>
    where TSelf : class, ISearchableFile<TSelf>
{
    /// <summary>
    /// The key: the path compared and sorted by (the library's full path, a connection's lowered one).
    /// </summary>
    string FullName { get; }

    /// <summary>The name without its extension.</summary>
    string Name { get; }

    /// <summary>The extension with its dot; empty for a file without one.</summary>
    string Extension { get; }

    /// <summary>The size in bytes.</summary>
    long Size { get; }

    /// <summary>When the file was last changed.</summary>
    DateTime LastWriteTime { get; }

    /// <summary>The width in pixels of an image or video; null when not known.</summary>
    int? Width { get; }

    /// <summary>The height in pixels of an image or video; null when not known.</summary>
    int? Height { get; }

    /// <summary>The length in seconds of a video or audio file; null when not known.</summary>
    double? Duration { get; }

    /// <summary><see cref="Width"/> × <see cref="Height"/>, computed by the database.</summary>
    long? Pixels { get; }

    /// <summary>The name as the name sort orders it: the name itself, or a stored key of natural order.</summary>
    static abstract Expression<Func<TSelf, string?>> SortName { get; }

    /// <summary>
    /// Some rows may have no <see cref="SortName"/> yet: the name sort lists them after the others, by
    /// <see cref="FullName"/>.
    /// </summary>
    static abstract bool SortNameMayBeMissing { get; }

    /// <summary>Files with at least one tag.</summary>
    static abstract Expression<Func<TSelf, bool>> IsTagged { get; }

    /// <summary>Files with at least one of the tags <paramref name="ids"/>.</summary>
    static abstract Expression<Func<TSelf, bool>> HasAnyTag(int[] ids);

    /// <summary>Files with a favourite row for which <paramref name="mark"/> holds.</summary>
    static abstract Expression<Func<TSelf, bool>> HasMark(Expression<Func<Data.FileMark, bool>> mark);

    /// <summary>Files with a playback row for which <paramref name="state"/> holds.</summary>
    static abstract Expression<Func<TSelf, bool>> HasPlayback(Expression<Func<Data.PlaybackState, bool>> state);

    /// <summary>The rating as the rating sort orders it; null when the file has none.</summary>
    static abstract Expression<Func<TSelf, int?>> SortRating { get; }

    /// <summary>Files with a rating.</summary>
    static abstract Expression<Func<TSelf, bool>> IsRated { get; }

    /// <summary>
    /// Files whose rating compares with <paramref name="stars"/> as <paramref name="comparison"/> says; never those
    /// without a rating.
    /// </summary>
    static abstract Expression<Func<TSelf, bool>> RatedAs(SizeComparison comparison, int stars);

    /// <summary>
    /// Files a scan found <paramref name="flag"/> on (<see cref="Indexing.FileHealthFlags"/>); never those not checked
    /// yet.
    /// </summary>
    static abstract Expression<Func<TSelf, bool>> HasHealthFlag(int flag);

    /// <summary>When a picture or video was taken, as the date taken sort orders it; null when not known.</summary>
    static abstract Expression<Func<TSelf, DateTime?>> SortTakenAt { get; }

    /// <summary>
    /// Files whose photo details match <paramref name="filter"/> (<c>taken:</c>, <c>camera:</c>, <c>iso:</c>,
    /// <c>gps:</c>); never those whose details don't say.
    /// </summary>
    static abstract Expression<Func<TSelf, bool>> PhotoDetail(PhotoFilter filter);

    /// <summary>An audio file's artist, as the artist sort orders it; null when not known.</summary>
    static abstract Expression<Func<TSelf, string?>> SortArtist { get; }

    /// <summary>
    /// Files whose music tags match <paramref name="filter"/> (<c>artist:</c>, <c>album:</c>, <c>genre:</c>,
    /// <c>year:</c>); never those whose tags don't say.
    /// </summary>
    static abstract Expression<Func<TSelf, bool>> MusicTag(MusicFilter filter);

    /// <summary>
    /// Files whose description matches <paramref name="filter"/> (<c>desc:</c>): has one, has none, holds a text.
    /// </summary>
    static abstract Expression<Func<TSelf, bool>> Described(NoteFilter filter);
}
