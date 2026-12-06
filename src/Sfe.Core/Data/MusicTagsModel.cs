using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Otools.Net.Sfe.Core.Indexing.Music;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The music tags columns of <see cref="FileEntry"/> (agents/docs/features/music-tags.md): every value of
/// <see cref="MusicTags"/>, a few short texts and numbers per audio file. New since 2.1 (migration <c>MusicTags</c>):
/// an existing SQLite index gets the nullable columns and the indexes from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class MusicTagsModel
{
    public static void Configure(EntityTypeBuilder<FileEntry> entity, ModelDialect dialect)
    {
        entity.Property(f => f.TrackTitle).HasMaxLength(MusicTagsBuilder.MaxTextLength);
        // Searched (artist:, album:, genre:) and sorted without case, as names are.
        entity.Property(f => f.Artist).HasMaxLength(MusicTagsBuilder.MaxTextLength);
        entity.Property(f => f.AlbumArtist).HasMaxLength(MusicTagsBuilder.MaxTextLength);
        entity.Property(f => f.Album).HasMaxLength(MusicTagsBuilder.MaxTextLength);
        entity.Property(f => f.Genre).HasMaxLength(MusicTagsBuilder.MaxTextLength);
        dialect.CaseInsensitive(entity.Property(f => f.Artist));
        dialect.CaseInsensitive(entity.Property(f => f.AlbumArtist));
        dialect.CaseInsensitive(entity.Property(f => f.Album));
        dialect.CaseInsensitive(entity.Property(f => f.Genre));
        // Search results sorted by artist: the value alone, as the other sorts' indexes (ties by path).
        entity.HasIndex(f => f.Artist);
        // The files the "Read music tags" task has left: audio files (by extension) not read by the current reader, in
        // id order, as the photo details' (Id spelled out for PostgreSQL).
        entity.HasIndex(f => new
        {
            f.Extension,
            f.MusicTagsVersion,
            f.Id,
        });
    }
}
