namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// What an audio file's tags say about the music it holds (agents/docs/features/music-tags.md): read by
/// <see cref="MusicTagsReader"/> from ID3, APE, Vorbis comments, MP4 atoms, RIFF INFO or ASF, kept in the index's
/// columns, and given with the listed file.
/// </summary>
/// <param name="Title">The track's title.</param>
/// <param name="Artist">Who performs it.</param>
/// <param name="AlbumArtist">The artist of the whole album (compilations: "Various Artists").</param>
/// <param name="Album">The album it is on.</param>
/// <param name="Track">Its number on the album (or the disc), from 1.</param>
/// <param name="Disc">The disc of the album it is on, from 1.</param>
/// <param name="Year">The year it was released.</param>
/// <param name="Genre">Its genre, as written (an ID3 genre number is turned into its name).</param>
public sealed record MusicTags(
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
    /// <summary>A file read whose tags say nothing (or that holds none).</summary>
    public static MusicTags None { get; } = new(null, null, null, null, null, null, null, null);

    /// <summary>Nothing is known.</summary>
    internal bool IsEmpty => this == None;
}
