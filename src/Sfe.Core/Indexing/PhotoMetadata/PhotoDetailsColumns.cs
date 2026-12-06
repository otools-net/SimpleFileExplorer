using Microsoft.EntityFrameworkCore.ChangeTracking;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The photo details a <see cref="FileEntry"/> keeps (agents/docs/features/photo-details.md), written by scans and by
/// the "Read photo details" task alike.
/// </summary>
internal static class PhotoDetailsColumns
{
    /// <summary>
    /// The columns set from <paramref name="details"/>, with the reader's version; all of them emptied when the file
    /// couldn't be read (null), so that the task reads it again.
    /// </summary>
    public static void Write(FileEntry entry, PhotoDetails? details)
    {
        entry.TakenAt = details?.TakenAt;
        entry.TakenAtOffset = details?.TakenAtOffset is { } offset ? (short)offset.TotalMinutes : null;
        entry.CameraMake = details?.CameraMake;
        entry.CameraModel = details?.CameraModel;
        entry.Latitude = details?.Latitude;
        entry.Longitude = details?.Longitude;
        entry.Iso = details?.Iso;
        entry.DetailsVersion = details is null ? null : PhotoDetailsReader.Version;
    }

    /// <summary>
    /// The columns of an entry attached with only some of its stored values marked as changed, so that an empty value
    /// (a date the file no longer has) is written too.
    /// </summary>
    public static void MarkWritten(EntityEntry<FileEntry> entry)
    {
        entry.Property(f => f.TakenAt).IsModified = true;
        entry.Property(f => f.TakenAtOffset).IsModified = true;
        entry.Property(f => f.CameraMake).IsModified = true;
        entry.Property(f => f.CameraModel).IsModified = true;
        entry.Property(f => f.Latitude).IsModified = true;
        entry.Property(f => f.Longitude).IsModified = true;
        entry.Property(f => f.Iso).IsModified = true;
        entry.Property(f => f.DetailsVersion).IsModified = true;
    }

    /// <summary>The file's details were not read by this version of the reader (or not at all).</summary>
    public static bool AreDue(int? version) => version is null || version < PhotoDetailsReader.Version;
}
