namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// What a picture or video says about itself in its EXIF, XMP, IPTC or QuickTime metadata: when and where it was taken,
/// with what, and the title, keywords and rating someone gave it. Every value is null (or empty) when the file doesn't
/// say (agents/docs/features/photo-details.md).
/// </summary>
public sealed record PhotoDetails
{
    /// <summary>A file read, with nothing found in it.</summary>
    public static readonly PhotoDetails None = new();

    /// <summary>
    /// When it was taken, as the camera's clock showed it (local time where it was taken, <see cref="DateTimeKind"/>
    /// unspecified), to the second.
    /// </summary>
    public DateTime? TakenAt { get; init; }

    /// <summary>
    /// The offset of <see cref="TakenAt"/> from UTC, when the file tells it (or tells the moment in UTC); null when
    /// the time is local and nothing says where.
    /// </summary>
    public TimeSpan? TakenAtOffset { get; init; }

    /// <summary>The camera's maker ("FUJIFILM").</summary>
    public string? CameraMake { get; init; }

    /// <summary>The camera's model ("X100V").</summary>
    public string? CameraModel { get; init; }

    /// <summary>The lens ("XF23mmF2 R WR").</summary>
    public string? Lens { get; init; }

    /// <summary>The exposure time in seconds (0.004 for 1/250 s).</summary>
    public double? ExposureSeconds { get; init; }

    /// <summary>The aperture's f-number (2.8 for f/2.8).</summary>
    public double? FNumber { get; init; }

    /// <summary>The sensitivity (ISO speed).</summary>
    public int? Iso { get; init; }

    /// <summary>The focal length in millimetres, as the lens had it (not the 35 mm equivalent).</summary>
    public double? FocalLength { get; init; }

    /// <summary>Degrees north (negative: south), WGS 84; set together with <see cref="Longitude"/>.</summary>
    public double? Latitude { get; init; }

    /// <summary>Degrees east (negative: west), WGS 84; set together with <see cref="Latitude"/>.</summary>
    public double? Longitude { get; init; }

    /// <summary>The title someone gave it.</summary>
    public string? Title { get; init; }

    /// <summary>Its keywords, each once (compared without case), in the order found.</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];

    /// <summary>
    /// The stars someone gave it in another program, 1 to 5; null when unrated (0) or rejected (-1).
    /// </summary>
    public int? Rating { get; init; }
}
