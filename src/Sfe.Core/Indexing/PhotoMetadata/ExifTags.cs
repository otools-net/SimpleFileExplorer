using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The EXIF block (CIPA DC-008): the camera's IFD0, the Exif sub-IFD and the GPS IFD, as MetadataExtractor decodes
/// them. A RAW or TIFF file may hold several IFD0s (one per picture): the first that has a tag gives it.
/// </summary>
internal static class ExifTags
{
    /// <summary>What the EXIF block tells, but the date it was digitised (<see cref="AddDigitized"/>).</summary>
    public static void Add(IReadOnlyList<MetadataDirectory> directories, PhotoDetailsBuilder details)
    {
        var main = directories.OfType<ExifIfd0Directory>().ToList();
        var sub = directories.OfType<ExifSubIfdDirectory>().ToList();
        details.AddTaken(
            TakenTime.FromExif(
                First(sub, ExifDirectoryBase.TagDateTimeOriginal),
                First(sub, ExifDirectoryBase.TagTimeZoneOriginal)
            )
        );
        details.AddCamera(First(main, ExifDirectoryBase.TagMake), First(main, ExifDirectoryBase.TagModel));
        details.AddLens(First(sub, ExifDirectoryBase.TagLensModel));
        details.AddExposure(Rational(sub, ExifDirectoryBase.TagExposureTime));
        details.AddFNumber(Rational(sub, ExifDirectoryBase.TagFNumber));
        details.AddIso(Integer(sub, ExifDirectoryBase.TagIsoEquivalent) ?? Integer(sub, ExifDirectoryBase.TagIsoSpeed));
        details.AddFocalLength(Rational(sub, ExifDirectoryBase.TagFocalLength));
        details.AddLocation(Location(directories));
        details.AddTitle(Description(main, ExifDirectoryBase.TagWinTitle));
        details.AddKeywords(Description(main, ExifDirectoryBase.TagWinKeywords)?.Split(';') ?? []);
        details.AddRating(Integer(main, ExifDirectoryBase.TagRating));
    }

    /// <summary>
    /// When the picture was digitised: a scan's date, or the date taken for cameras that only write this one. After
    /// XMP and IPTC, whose date taken is more likely to be the one someone set.
    /// </summary>
    public static void AddDigitized(IReadOnlyList<MetadataDirectory> directories, PhotoDetailsBuilder details)
    {
        var sub = directories.OfType<ExifSubIfdDirectory>().ToList();
        details.AddTaken(
            TakenTime.FromExif(
                First(sub, ExifDirectoryBase.TagDateTimeDigitized),
                First(sub, ExifDirectoryBase.TagTimeZoneDigitized)
            )
        );
    }

    private static (double Latitude, double Longitude)? Location(IReadOnlyList<MetadataDirectory> directories)
    {
        foreach (var gps in directories.OfType<GpsDirectory>())
        {
            if (gps.TryGetGeoLocation(out var location) && !location.IsZero)
                return (location.Latitude, location.Longitude);
        }

        return null;
    }

    private static string? First<T>(List<T> directories, int tag)
        where T : MetadataDirectory =>
        directories.Select(d => d.GetString(tag)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    /// <summary>The tag as MetadataExtractor describes it: Windows' XP tags are UTF-16 bytes, decoded there.</summary>
    private static string? Description<T>(List<T> directories, int tag)
        where T : MetadataDirectory =>
        directories
            .Where(d => d.ContainsTag(tag))
            .Select(d => d.GetDescription(tag))
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static double? Rational<T>(List<T> directories, int tag)
        where T : MetadataDirectory
    {
        foreach (var directory in directories)
        {
            if (directory.TryGetRational(tag, out var value) && value.Denominator != 0)
                return value.ToDouble();
        }

        return null;
    }

    private static int? Integer<T>(List<T> directories, int tag)
        where T : MetadataDirectory
    {
        foreach (var directory in directories)
        {
            if (directory.TryGetInt32(tag, out var value))
                return value;
        }

        return null;
    }
}
