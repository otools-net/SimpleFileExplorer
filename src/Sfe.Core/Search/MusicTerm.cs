namespace Otools.Net.Sfe.Core.Search;

/// <summary>What a term of the music tags (<see cref="MusicFilter"/>) compares.</summary>
public enum MusicTerm
{
    /// <summary><c>artist:</c>: the artist or the album's artist.</summary>
    Artist,

    /// <summary><c>album:</c>: the album.</summary>
    Album,

    /// <summary><c>genre:</c>: the genre.</summary>
    Genre,

    /// <summary><c>year:</c>: the year of release.</summary>
    Year,
}
