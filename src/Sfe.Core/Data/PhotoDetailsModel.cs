using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The photo details columns of <see cref="FileEntry"/> (agents/docs/features/photo-details.md): those searches filter
/// and sort on; the rest of the details is read from the file when shown. New since 2.1 (migration
/// <c>PhotoDetails</c>): an existing SQLite index gets the nullable columns and the indexes from
/// <see cref="DatabaseSchema"/>.
/// </summary>
internal static class PhotoDetailsModel
{
    public static void Configure(EntityTypeBuilder<FileEntry> entity, ModelDialect dialect)
    {
        entity.Property(f => f.CameraMake).HasMaxLength(PhotoDetailsBuilder.MaxNameLength);
        entity.Property(f => f.CameraModel).HasMaxLength(PhotoDetailsBuilder.MaxNameLength);
        dialect.CaseInsensitive(entity.Property(f => f.CameraMake));
        dialect.CaseInsensitive(entity.Property(f => f.CameraModel));
        // Search results sorted by date taken: the value alone, as the other sorts' indexes (ties by path are rare
        // and a second copy of every path would double the index).
        entity.HasIndex(f => f.TakenAt);
        // "On this day" (migration OnThisDay): the pictures of one month and day, every year, newest first, read from
        // the index alone. Computed: it fills itself for the rows already read, on every provider.
        dialect.TakenMonthDay(entity.Property(f => f.TakenMonthDay));
        entity.HasIndex(f => new { f.TakenMonthDay, f.TakenAt });
        // The files the "Read photo details" task has left: pictures and videos (by extension) not read by the current
        // reader, in id order. The task walks it one extension at a time; counting them, and telling at start whether
        // any are left, seeks here instead of reading every row. Id is spelled out: PostgreSQL's indexes don't carry
        // the key as SQL Server's and SQLite's do.
        entity.HasIndex(f => new
        {
            f.Extension,
            f.DetailsVersion,
            f.Id,
        });
    }
}
