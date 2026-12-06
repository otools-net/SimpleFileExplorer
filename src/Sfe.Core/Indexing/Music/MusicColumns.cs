namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// The music tags columns of an index row as a query reads them (a projection: EF builds it in SQL), turned into the
/// <see cref="MusicTags"/> an item shows by <see cref="Tags"/>.
/// </summary>
/// <param name="Version"><c>MusicTagsVersion</c>: null when the tags weren't read.</param>
/// <param name="Title"><c>TrackTitle</c>.</param>
/// <param name="Artist"><c>Artist</c>.</param>
/// <param name="AlbumArtist"><c>AlbumArtist</c>.</param>
/// <param name="Album"><c>Album</c>.</param>
/// <param name="Track"><c>TrackNumber</c>.</param>
/// <param name="Disc"><c>DiscNumber</c>.</param>
/// <param name="Year"><c>ReleaseYear</c>.</param>
/// <param name="Genre"><c>Genre</c>.</param>
public sealed record MusicColumns(
    int? Version,
    string? Title,
    string? Artist,
    string? AlbumArtist,
    string? Album,
    int? Track,
    int? Disc,
    int? Year,
    string? Genre
)
{
    /// <summary>The tags; null when they weren't read, or say nothing.</summary>
    public MusicTags? Tags() =>
        MusicTagsColumns.Of(Version, new MusicTags(Title, Artist, AlbumArtist, Album, Track, Disc, Year, Genre));
}
