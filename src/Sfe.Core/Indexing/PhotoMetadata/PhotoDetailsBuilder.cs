using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// Gathers <see cref="PhotoDetails"/> from the metadata blocks of a file, the most trusted first: a value already
/// found is kept (each setter only fills what is still missing), keywords are added up.
/// </summary>
internal sealed class PhotoDetailsBuilder
{
    /// <summary>Longest camera maker or model kept: the index's columns (anything longer is not a name).</summary>
    public const int MaxNameLength = 100;

    /// <summary>Longest title or lens name kept.</summary>
    private const int MaxTextLength = 500;

    /// <summary>Most keywords kept.</summary>
    private const int MaxKeywords = 200;

    private readonly List<string> _keywords = [];
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    public TakenTime? Taken { get; private set; }

    public string? CameraMake { get; private set; }

    public string? CameraModel { get; private set; }

    public string? Lens { get; private set; }

    public double? ExposureSeconds { get; private set; }

    public double? FNumber { get; private set; }

    public int? Iso { get; private set; }

    public double? FocalLength { get; private set; }

    public (double Latitude, double Longitude)? Location { get; private set; }

    public string? Title { get; private set; }

    public int? Rating { get; private set; }

    public void AddTaken(TakenTime? taken) => Taken ??= taken;

    public void AddCamera(string? make, string? model)
    {
        CameraMake ??= Clean(make, MaxNameLength);
        CameraModel ??= Clean(model, MaxNameLength);
    }

    public void AddLens(string? lens) => Lens ??= Clean(lens, MaxTextLength);

    public void AddExposure(double? seconds) => ExposureSeconds ??= Positive(seconds);

    public void AddFNumber(double? value) => FNumber ??= Positive(value);

    public void AddIso(int? iso) => Iso ??= iso is > 0 ? iso : null;

    public void AddFocalLength(double? millimetres) => FocalLength ??= Positive(millimetres);

    public void AddLocation((double Latitude, double Longitude)? location) =>
        Location ??= location is { } point && Coordinates.IsPlausible(point.Latitude, point.Longitude) ? point : null;

    public void AddTitle(string? title) => Title ??= Clean(title, MaxTextLength);

    /// <summary>The stars, when 1 to 5 (0 is "not rated", -1 "rejected" in XMP and Windows).</summary>
    public void AddRating(double? stars) =>
        Rating ??= stars is >= 1 and <= FileEntry.MaxRating ? (int)Math.Round(stars.Value) : null;

    public void AddKeywords(IEnumerable<string?> keywords)
    {
        foreach (var keyword in keywords)
        {
            if (_keywords.Count >= MaxKeywords)
                return;
            if (Clean(keyword, MaxTextLength) is { } clean && _seen.Add(clean))
                _keywords.Add(clean);
        }
    }

    public PhotoDetails Build()
    {
        if (IsEmpty)
            return PhotoDetails.None;
        return new PhotoDetails
        {
            TakenAt = Taken?.Local,
            TakenAtOffset = Taken?.Offset,
            CameraMake = CameraMake,
            CameraModel = CameraModel,
            Lens = Lens,
            ExposureSeconds = ExposureSeconds,
            FNumber = FNumber,
            Iso = Iso,
            FocalLength = FocalLength,
            Latitude = Location?.Latitude,
            Longitude = Location?.Longitude,
            Title = Title,
            Keywords = [.. _keywords],
            Rating = Rating,
        };
    }

    /// <summary>Nothing was found.</summary>
    private bool IsEmpty =>
        Taken is null
        && CameraMake is null
        && CameraModel is null
        && Lens is null
        && ExposureSeconds is null
        && FNumber is null
        && Iso is null
        && FocalLength is null
        && Location is null
        && Title is null
        && Rating is null
        && _keywords.Count == 0;

    /// <summary>The text without the padding cameras leave (spaces, NULs); null when nothing is left.</summary>
    internal static string? Clean(string? value, int maxLength)
    {
        var text = value?.Replace('\0', ' ').Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        return text.Length > maxLength ? text[..maxLength].TrimEnd() : text;
    }

    private static double? Positive(double? value) =>
        value is > 0 and < double.PositiveInfinity && !double.IsNaN(value.Value) ? value : null;
}
