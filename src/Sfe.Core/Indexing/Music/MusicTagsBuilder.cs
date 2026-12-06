using System.Globalization;
using System.Text;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// Gathers the values of <see cref="MusicTags"/> as a file's tags give them, the first source read winning (ID3v2
/// before APE before ID3v1): texts cleaned and cut to <see cref="MaxTextLength"/>, numbers taken from their text.
/// </summary>
internal sealed class MusicTagsBuilder
{
    /// <summary>Longest text kept (the index's columns): longer ones are cut.</summary>
    public const int MaxTextLength = 200;

    /// <summary>Highest track number kept; more is a broken tag.</summary>
    private const int MaxTrack = 9999;

    /// <summary>Highest disc number kept.</summary>
    private const int MaxDisc = 999;

    private string? _title;
    private string? _artist;
    private string? _albumArtist;
    private string? _album;
    private int? _track;
    private int? _disc;
    private int? _year;
    private string? _genre;

    /// <summary>Every value is known: the other sources need not be read.</summary>
    public bool IsComplete =>
        _title is not null
        && _artist is not null
        && _albumArtist is not null
        && _album is not null
        && _track is not null
        && _disc is not null
        && _year is not null
        && _genre is not null;

    /// <summary>Takes <paramref name="text"/> for <paramref name="field"/> unless a value is known already.</summary>
    public void Set(MusicField field, string? text)
    {
        switch (field)
        {
            case MusicField.Title:
                _title ??= Clean(text);
                break;
            case MusicField.Artist:
                _artist ??= Clean(text);
                break;
            case MusicField.AlbumArtist:
                _albumArtist ??= Clean(text);
                break;
            case MusicField.Album:
                _album ??= Clean(text);
                break;
            case MusicField.Track:
                _track ??= Number(text, MaxTrack);
                break;
            case MusicField.Disc:
                _disc ??= Number(text, MaxDisc);
                break;
            case MusicField.Year:
                _year ??= Year(text);
                break;
            default:
                _genre ??= Clean(text);
                break;
        }
    }

    /// <summary>Takes a number given as a number (MP4's track atom, ASF's double words).</summary>
    public void Set(MusicField field, long number) =>
        Set(field, number > 0 ? number.ToString(CultureInfo.InvariantCulture) : null);

    /// <summary>What was gathered.</summary>
    public MusicTags Build() => new(_title, _artist, _albumArtist, _album, _track, _disc, _year, _genre);

    /// <summary>
    /// The text without control characters (NULs that end a value included) nor spaces around it, cut to
    /// <see cref="MaxTextLength"/> without splitting a character; null when nothing is left.
    /// </summary>
    internal static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var end = text.IndexOf('\0');
        var value = end < 0 ? text : text[..end];
        var kept = new StringBuilder(value.Length);
        foreach (var c in value)
            kept.Append(char.IsControl(c) ? ' ' : c);
        var cleaned = kept.ToString().Trim();
        if (cleaned.Length > MaxTextLength)
        {
            var cut = char.IsHighSurrogate(cleaned[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
            cleaned = cleaned[..cut].TrimEnd();
        }
        return cleaned.Length == 0 ? null : cleaned;
    }

    /// <summary>The number the text starts with ("3", "03", "3/12"), from 1 to <paramref name="max"/>.</summary>
    private static int? Number(string? text, int max)
    {
        var digits = LeadingDigits(text);
        return
            int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= 1
            && number <= max
            ? number
            : null;
    }

    /// <summary>The year a date starts with ("2004", "2004-05-01", "2004-05-01T10:00"), four digits.</summary>
    private static int? Year(string? text)
    {
        var digits = LeadingDigits(text);
        return digits.Length >= 4 && int.TryParse(digits[..4], CultureInfo.InvariantCulture, out var year) && year > 0
            ? year
            : null;
    }

    /// <summary>The ASCII digits at the start of the text, after spaces; at most 9 (an int).</summary>
    private static string LeadingDigits(string? text)
    {
        var trimmed = text?.TrimStart() ?? string.Empty;
        var count = 0;
        while (count < trimmed.Length && count < 9 && char.IsAsciiDigit(trimmed[count]))
            count++;
        return trimmed[..count];
    }
}
