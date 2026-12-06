using System.Globalization;
using MetadataExtractor;
using MetadataExtractor.Formats.QuickTime;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The metadata of QuickTime and MP4 videos: Apple's keys (<c>com.apple.quicktime.*</c>, Android's too) with the date,
/// the camera and the place; else the movie header's creation time, which is in UTC.
/// </summary>
internal static class QuickTimeTags
{
    public static void Add(IReadOnlyList<MetadataDirectory> directories, TimeZoneInfo zone, PhotoDetailsBuilder details)
    {
        foreach (var keys in directories.OfType<QuickTimeMetadataHeaderDirectory>())
        {
            if (keys.TryGetDateTime(QuickTimeMetadataHeaderDirectory.TagCreationDate, out var date))
                details.AddTaken(KeysDate(date, zone));
            details.AddCamera(
                keys.GetString(QuickTimeMetadataHeaderDirectory.TagMake)
                    ?? keys.GetString(QuickTimeMetadataHeaderDirectory.TagAndroidManufacturer),
                keys.GetString(QuickTimeMetadataHeaderDirectory.TagModel)
                    ?? keys.GetString(QuickTimeMetadataHeaderDirectory.TagAndroidModel)
            );
            details.AddLocation(
                Coordinates.FromIso6709(keys.GetString(QuickTimeMetadataHeaderDirectory.TagGpsLocation))
            );
            details.AddTitle(keys.GetString(QuickTimeMetadataHeaderDirectory.TagTitle));
            details.AddKeywords(keys.GetString(QuickTimeMetadataHeaderDirectory.TagKeywords)?.Split(',') ?? []);
        }

        foreach (var header in directories.OfType<QuickTimeMovieHeaderDirectory>())
        {
            if (header.TryGetDateTime(QuickTimeMovieHeaderDirectory.TagCreated, out var created))
                details.AddTaken(TakenTime.FromUtc(created, zone));
        }
    }

    /// <summary>
    /// The keys' creation date: MetadataExtractor turns "2024-07-14T10:30:15+0200" into the server's local time, so
    /// the moment is kept and the offset the file gave is lost; it is shown on <paramref name="zone"/>'s clock, as the
    /// movie header's. A date without offset stays the clock time it says.
    /// </summary>
    private static TakenTime? KeysDate(DateTime date, TimeZoneInfo zone) =>
        date.Kind switch
        {
            DateTimeKind.Local => TakenTime.FromUtc(date.ToUniversalTime(), zone),
            DateTimeKind.Utc => TakenTime.FromUtc(date, zone),
            _ => TakenTime.FromExif(date.ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture), null),
        };
}
