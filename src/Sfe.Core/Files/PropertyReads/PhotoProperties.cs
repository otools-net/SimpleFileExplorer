using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Files.PropertyReads;

/// <summary>
/// The details of a picture or video that its properties show (agents/docs/features/photo-details.md): read from the
/// file when it can be read, else what the index kept. Every value is null (keywords empty) when unknown.
/// </summary>
/// <param name="TakenAt">When it was taken, on the camera's clock (the local time where it was taken: no zone).</param>
/// <param name="TakenAtOffset">Minutes east of UTC of <paramref name="TakenAt"/>, when the file says.</param>
/// <param name="CameraMake">The camera's maker.</param>
/// <param name="CameraModel">The camera's model.</param>
/// <param name="Lens">The lens.</param>
/// <param name="ExposureSeconds">The exposure time in seconds.</param>
/// <param name="FNumber">The aperture's f-number.</param>
/// <param name="Iso">The sensitivity.</param>
/// <param name="FocalLength">The focal length in millimetres.</param>
/// <param name="Latitude">Degrees north where it was taken (WGS 84).</param>
/// <param name="Longitude">Degrees east where it was taken (WGS 84).</param>
/// <param name="Title">The title someone gave it.</param>
/// <param name="Keywords">Its keywords.</param>
/// <param name="FromFile">Read from the file now; false: the index's columns (the file couldn't be read, or
/// isn't a picture or video), without lens, exposure, f-number, focal length, title or keywords.</param>
public sealed record PhotoProperties(
    DateTime? TakenAt,
    int? TakenAtOffset,
    string? CameraMake,
    string? CameraModel,
    string? Lens,
    double? ExposureSeconds,
    double? FNumber,
    int? Iso,
    double? FocalLength,
    double? Latitude,
    double? Longitude,
    string? Title,
    IReadOnlyList<string> Keywords,
    bool FromFile
)
{
    /// <summary>Nothing known.</summary>
    public static readonly PhotoProperties None = new(
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        [],
        false
    );

    /// <summary>What the file says.</summary>
    public static PhotoProperties Of(PhotoDetails details) =>
        new(
            details.TakenAt,
            details.TakenAtOffset is { } offset ? (int)offset.TotalMinutes : null,
            details.CameraMake,
            details.CameraModel,
            details.Lens,
            details.ExposureSeconds,
            details.FNumber,
            details.Iso,
            details.FocalLength,
            details.Latitude,
            details.Longitude,
            details.Title,
            details.Keywords,
            true
        );

    /// <summary>What the index kept of the file (the searched columns only).</summary>
    public static PhotoProperties Of(FileEntry row) =>
        None with
        {
            TakenAt = row.TakenAt,
            TakenAtOffset = row.TakenAtOffset,
            CameraMake = row.CameraMake,
            CameraModel = row.CameraModel,
            Iso = row.Iso,
            Latitude = row.Latitude,
            Longitude = row.Longitude,
        };
}
