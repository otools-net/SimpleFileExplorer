using System.Globalization;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// When a picture or video was taken: the clock time where it was taken, and its offset from UTC if known.
/// </summary>
/// <param name="Local">The time as the camera's clock showed it (<see cref="DateTimeKind.Unspecified"/>), whole
/// seconds.</param>
/// <param name="Offset">Its offset from UTC; null when the file gives none.</param>
public readonly record struct TakenTime(DateTime Local, TimeSpan? Offset)
{
    /// <summary>
    /// Earlier dates are a camera's unset clock or a placeholder, not a date someone took a picture on.
    /// </summary>
    private const int FirstYear = 1800;

    private static readonly string[] ExifFormats =
    [
        "yyyy:MM:dd HH:mm:ss",
        "yyyy:MM:dd HH:mm",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy:MM:dd",
    ];

    private static readonly string[] IsoFormats =
    [
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mmK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-dd",
    ];

    /// <summary>
    /// An EXIF date ("2024:07:14 10:30:15", the local time where it was taken) with its EXIF offset ("+02:00"), if any;
    /// null when the date is missing, blank ("0000:00:00 00:00:00") or not a date.
    /// </summary>
    public static TakenTime? FromExif(string? value, string? offset)
    {
        var text = value?.Trim().TrimEnd('\0');
        if (
            string.IsNullOrEmpty(text)
            || !DateTime.TryParseExact(
                text,
                ExifFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var local
            )
        )
        {
            return null;
        }

        return Checked(local, ParseOffset(offset));
    }

    /// <summary>
    /// An ISO 8601 date as XMP and QuickTime write it ("2024-07-14T10:30:15+02:00", "…+0200", "…Z", or without
    /// offset); a date alone counts from midnight. Null when it isn't one, or tells less than the day.
    /// </summary>
    public static TakenTime? FromIso(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        // "+0200" (QuickTime) is read as "+02:00".
        if (text.Length > 5 && text[^5] is '+' or '-' && text[^4..].All(char.IsAsciiDigit))
            text = $"{text[..^2]}:{text[^2..]}";
        if (
            !DateTimeOffset.TryParseExact(
                text,
                IsoFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var moment
            )
        )
        {
            return null;
        }

        var hasOffset = text.Length > 10 && (text.EndsWith('Z') || text[10..].Any(c => c is '+' or '-'));
        return Checked(moment.DateTime, hasOffset ? moment.Offset : null);
    }

    /// <summary>
    /// A moment in UTC (a QuickTime movie header), shown on <paramref name="zone"/>'s clock: the file doesn't say
    /// where it was taken. Null before 1971: a zero date in the header (1904 or 1970) means it was never set.
    /// </summary>
    public static TakenTime? FromUtc(DateTime utc, TimeZoneInfo zone)
    {
        if (utc.Year < 1971)
            return null;
        var moment = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        var offset = zone.GetUtcOffset(moment);
        return Checked(moment.ToOffset(offset).DateTime, offset);
    }

    /// <summary>An IPTC date ("20240714") and time ("103015+0200"); null when the date is missing or wrong.</summary>
    public static TakenTime? FromIptc(string? date, string? time)
    {
        var day = date?.Trim().Replace(":", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        if (
            day is not { Length: 8 }
            || !DateTime.TryParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
        )
        {
            return null;
        }

        var clock = time?.Trim().Replace(":", "", StringComparison.Ordinal) ?? string.Empty;
        if (
            clock.Length < 6
            || !TimeSpan.TryParseExact(clock[..6], "hhmmss", CultureInfo.InvariantCulture, out var timeOfDay)
        )
        {
            return Checked(at, null);
        }

        var offset = clock.Length >= 11 ? ParseOffset($"{clock[6..9]}:{clock[9..11]}") : null;
        return Checked(at + timeOfDay, offset);
    }

    /// <summary>"+02:00", "-05:30" (EXIF's OffsetTime tags); null for anything else.</summary>
    internal static TimeSpan? ParseOffset(string? value)
    {
        var text = value?.Trim().TrimEnd('\0');
        if (text is not { Length: 6 } || text[0] is not ('+' or '-'))
            return null;
        if (!TimeSpan.TryParseExact(text[1..], @"hh\:mm", CultureInfo.InvariantCulture, out var offset))
            return null;
        if (offset > TimeSpan.FromHours(14))
            return null;
        return text[0] == '-' ? -offset : offset;
    }

    private static TakenTime? Checked(DateTime local, TimeSpan? offset)
    {
        if (local.Year < FirstYear)
            return null;
        var seconds = new DateTime(local.Ticks - local.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
        return new TakenTime(seconds, offset);
    }
}
