using System.Globalization;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// The genres ID3 numbers: 0 to 79 from the ID3v1 specification, 80 to 147 as Winamp extended them (the list every
/// player shares). ID3v1 stores the number; ID3v2 may write it as "(17)" or "17"; MP4's <c>gnre</c> atom stores it
/// plus one.
/// </summary>
internal static partial class Id3Genres
{
    private static readonly string[] Names =
    [
        "Blues",
        "Classic Rock",
        "Country",
        "Dance",
        "Disco",
        "Funk",
        "Grunge",
        "Hip-Hop",
        "Jazz",
        "Metal",
        "New Age",
        "Oldies",
        "Other",
        "Pop",
        "R&B",
        "Rap",
        "Reggae",
        "Rock",
        "Techno",
        "Industrial",
        "Alternative",
        "Ska",
        "Death Metal",
        "Pranks",
        "Soundtrack",
        "Euro-Techno",
        "Ambient",
        "Trip-Hop",
        "Vocal",
        "Jazz+Funk",
        "Fusion",
        "Trance",
        "Classical",
        "Instrumental",
        "Acid",
        "House",
        "Game",
        "Sound Clip",
        "Gospel",
        "Noise",
        "Alternative Rock",
        "Bass",
        "Soul",
        "Punk",
        "Space",
        "Meditative",
        "Instrumental Pop",
        "Instrumental Rock",
        "Ethnic",
        "Gothic",
        "Darkwave",
        "Techno-Industrial",
        "Electronic",
        "Pop-Folk",
        "Eurodance",
        "Dream",
        "Southern Rock",
        "Comedy",
        "Cult",
        "Gangsta",
        "Top 40",
        "Christian Rap",
        "Pop/Funk",
        "Jungle",
        "Native American",
        "Cabaret",
        "New Wave",
        "Psychedelic",
        "Rave",
        "Showtunes",
        "Trailer",
        "Lo-Fi",
        "Tribal",
        "Acid Punk",
        "Acid Jazz",
        "Polka",
        "Retro",
        "Musical",
        "Rock & Roll",
        "Hard Rock",
        // Winamp's
        "Folk",
        "Folk-Rock",
        "National Folk",
        "Swing",
        "Fast Fusion",
        "Bebop",
        "Latin",
        "Revival",
        "Celtic",
        "Bluegrass",
        "Avantgarde",
        "Gothic Rock",
        "Progressive Rock",
        "Psychedelic Rock",
        "Symphonic Rock",
        "Slow Rock",
        "Big Band",
        "Chorus",
        "Easy Listening",
        "Acoustic",
        "Humour",
        "Speech",
        "Chanson",
        "Opera",
        "Chamber Music",
        "Sonata",
        "Symphony",
        "Booty Bass",
        "Primus",
        "Porn Groove",
        "Satire",
        "Slow Jam",
        "Club",
        "Tango",
        "Samba",
        "Folklore",
        "Ballad",
        "Power Ballad",
        "Rhythmic Soul",
        "Freestyle",
        "Duet",
        "Punk Rock",
        "Drum Solo",
        "A Cappella",
        "Euro-House",
        "Dance Hall",
        "Goa",
        "Drum & Bass",
        "Club-House",
        "Hardcore",
        "Terror",
        "Indie",
        "BritPop",
        "Afro-Punk",
        "Polsk Punk",
        "Beat",
        "Christian Gangsta Rap",
        "Heavy Metal",
        "Black Metal",
        "Crossover",
        "Contemporary Christian",
        "Christian Rock",
        "Merengue",
        "Salsa",
        "Thrash Metal",
        "Anime",
        "JPop",
        "Synthpop",
    ];

    /// <summary>The genre numbered so; null when the list has none (255 is ID3v1's "none").</summary>
    public static string? Name(int number) => number >= 0 && number < Names.Length ? Names[number] : null;

    /// <summary>
    /// An ID3v2 genre text with its numbers turned into names: "(17)" and "17" give "Rock", "(17)Live" gives "Live"
    /// (the text refines the number), "(RX)" and "(CR)" give "Remix" and "Cover"; any other text stays.
    /// </summary>
    public static string? FromId3v2(string? text)
    {
        if (text is null)
            return null;
        var trimmed = text.Trim();
        if (int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var bare))
            return Name(bare) ?? trimmed;

        var match = Reference().Match(trimmed);
        if (!match.Success)
            return trimmed;
        var rest = trimmed[match.Length..].Trim();
        if (rest.Length > 0)
            return rest;
        return match.Groups["ref"].Value switch
        {
            "RX" => "Remix",
            "CR" => "Cover",
            var number => Name(int.Parse(number, CultureInfo.InvariantCulture)) ?? trimmed,
        };
    }

    [GeneratedRegex(@"^\((?<ref>[0-9]{1,3}|RX|CR)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Reference();
}
