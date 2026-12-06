using System.Globalization;
using MetadataExtractor.Formats.Xmp;
using XmpCore;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The XMP packet (ISO 16684-1): Dublin Core's title and subjects, the XMP basic rating, and the EXIF, TIFF and
/// Photoshop schemas programs copy the camera's values into.
/// </summary>
internal static class XmpTags
{
    private const string DublinCore = "http://purl.org/dc/elements/1.1/";
    private const string Basic = "http://ns.adobe.com/xap/1.0/";
    private const string Exif = "http://ns.adobe.com/exif/1.0/";
    private const string ExifEx = "http://cipa.jp/exif/1.0/";
    private const string ExifAux = "http://ns.adobe.com/exif/1.0/aux/";
    private const string Tiff = "http://ns.adobe.com/tiff/1.0/";
    private const string Photoshop = "http://ns.adobe.com/photoshop/1.0/";

    /// <summary>What the XMP packets tell; a packet that can't be walked is skipped.</summary>
    public static void Add(IReadOnlyList<MetadataDirectory> directories, PhotoDetailsBuilder details)
    {
        foreach (var xmp in directories.OfType<XmpDirectory>())
        {
            if (xmp.XmpMeta is not { } meta)
                continue;
            try
            {
                AddFrom(meta, details);
            }
            catch (XmpException)
            {
                // A malformed packet: the other blocks still count.
            }
        }
    }

    private static void AddFrom(IXmpMeta meta, PhotoDetailsBuilder details)
    {
        details.AddTaken(
            TakenTime.FromIso(meta.GetPropertyString(Exif, "DateTimeOriginal"))
                ?? TakenTime.FromIso(meta.GetPropertyString(Photoshop, "DateCreated"))
        );
        details.AddCamera(meta.GetPropertyString(Tiff, "Make"), meta.GetPropertyString(Tiff, "Model"));
        details.AddLens(meta.GetPropertyString(ExifEx, "LensModel") ?? meta.GetPropertyString(ExifAux, "Lens"));
        details.AddIso(Integer(First(meta, Exif, "ISOSpeedRatings")) ?? Integer(First(meta, ExifEx, "ISOSpeed")));
        details.AddLocation(Location(meta));
        details.AddTitle(meta.GetLocalizedText(DublinCore, "title", string.Empty, "x-default")?.Value);
        details.AddKeywords(Items(meta, DublinCore, "subject"));
        details.AddRating(Number(meta.GetPropertyString(Basic, "Rating")));
    }

    private static (double Latitude, double Longitude)? Location(IXmpMeta meta)
    {
        if (Coordinates.FromXmp(meta.GetPropertyString(Exif, "GPSLatitude")) is not { } latitude)
            return null;
        if (Coordinates.FromXmp(meta.GetPropertyString(Exif, "GPSLongitude")) is not { } longitude)
            return null;
        return (latitude, longitude);
    }

    /// <summary>The first item of an array property, or the property itself when it is a plain value.</summary>
    private static string? First(IXmpMeta meta, string schema, string name)
    {
        if (!meta.DoesPropertyExist(schema, name))
            return null;
        var property = meta.GetProperty(schema, name);
        if (property?.Options.IsArray != true)
            return property?.Value;
        return meta.CountArrayItems(schema, name) > 0 ? meta.GetArrayItem(schema, name, 1)?.Value : null;
    }

    private static IEnumerable<string?> Items(IXmpMeta meta, string schema, string name)
    {
        if (!meta.DoesPropertyExist(schema, name))
            yield break;
        var count = meta.CountArrayItems(schema, name);
        for (var index = 1; index <= count; index++)
            yield return meta.GetArrayItem(schema, name, index)?.Value;
    }

    private static int? Integer(string? text) =>
        Number(text) is { } value && Math.Abs(value) < int.MaxValue ? (int)Math.Round(value) : null;

    private static double? Number(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}
