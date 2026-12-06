namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>A value of <see cref="MusicTags"/>, as each tag format names it in its own way.</summary>
internal enum MusicField
{
    /// <summary><see cref="MusicTags.Title"/>.</summary>
    Title,

    /// <summary><see cref="MusicTags.Artist"/>.</summary>
    Artist,

    /// <summary><see cref="MusicTags.AlbumArtist"/>.</summary>
    AlbumArtist,

    /// <summary><see cref="MusicTags.Album"/>.</summary>
    Album,

    /// <summary><see cref="MusicTags.Track"/>, as text ("3", "03", "3/12").</summary>
    Track,

    /// <summary><see cref="MusicTags.Disc"/>, as text ("1", "1/2").</summary>
    Disc,

    /// <summary><see cref="MusicTags.Year"/>, as text ("2004", "2004-05-01").</summary>
    Year,

    /// <summary><see cref="MusicTags.Genre"/>, as text ("Rock", or ID3's "(17)").</summary>
    Genre,
}
