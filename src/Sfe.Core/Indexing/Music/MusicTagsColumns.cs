using Microsoft.EntityFrameworkCore.ChangeTracking;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// The music tags a <see cref="FileEntry"/> keeps (agents/docs/features/music-tags.md), written by scans and by the
/// "Read music tags" task alike.
/// </summary>
internal static class MusicTagsColumns
{
    /// <summary>
    /// The columns set from <paramref name="tags"/>, with the reader's version; all of them emptied when the file
    /// couldn't be read (null), so that the task reads it again.
    /// </summary>
    public static void Write(FileEntry entry, MusicTags? tags)
    {
        entry.TrackTitle = tags?.Title;
        entry.Artist = tags?.Artist;
        entry.AlbumArtist = tags?.AlbumArtist;
        entry.Album = tags?.Album;
        entry.TrackNumber = tags?.Track;
        entry.DiscNumber = tags?.Disc;
        entry.ReleaseYear = tags?.Year;
        entry.Genre = tags?.Genre;
        entry.MusicTagsVersion = tags is null ? null : MusicTagsReader.Version;
    }

    /// <summary>
    /// The columns of an entry attached with only some of its stored values marked as changed, so that an empty value
    /// (an album the file no longer names) is written too.
    /// </summary>
    public static void MarkWritten(EntityEntry<FileEntry> entry)
    {
        entry.Property(f => f.TrackTitle).IsModified = true;
        entry.Property(f => f.Artist).IsModified = true;
        entry.Property(f => f.AlbumArtist).IsModified = true;
        entry.Property(f => f.Album).IsModified = true;
        entry.Property(f => f.TrackNumber).IsModified = true;
        entry.Property(f => f.DiscNumber).IsModified = true;
        entry.Property(f => f.ReleaseYear).IsModified = true;
        entry.Property(f => f.Genre).IsModified = true;
        entry.Property(f => f.MusicTagsVersion).IsModified = true;
    }

    /// <summary>The file's tags were not read by this version of the reader (or not at all).</summary>
    public static bool AreDue(int? version) => version is null || version < MusicTagsReader.Version;

    /// <summary>The tags the row keeps; null when they weren't read, or say nothing.</summary>
    public static MusicTags? Of(FileEntry row) =>
        Of(
            row.MusicTagsVersion,
            new MusicTags(
                row.TrackTitle,
                row.Artist,
                row.AlbumArtist,
                row.Album,
                row.TrackNumber,
                row.DiscNumber,
                row.ReleaseYear,
                row.Genre
            )
        );

    /// <summary>
    /// The tags read from the columns; null when they weren't read (<paramref name="version"/>) or are empty.
    /// </summary>
    public static MusicTags? Of(int? version, MusicTags tags) => version is null || tags.IsEmpty ? null : tags;
}
