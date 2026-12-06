using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The picture hash columns of <see cref="FileEntry"/> (agents/docs/features/similar-pictures.md). New since 2.1
/// (migration <c>PictureHashes</c>): an existing SQLite index gets the nullable columns and the indexes from
/// <see cref="DatabaseSchema"/>.
/// </summary>
internal static class PictureHashModel
{
    public static void Configure(EntityTypeBuilder<FileEntry> entity)
    {
        // The pictures the "Hash pictures" task has left: by extension, not hashed by the current version, in id
        // order; as the photo details' index (Id spelled out: PostgreSQL's indexes don't carry the key).
        entity.HasIndex(f => new
        {
            f.Extension,
            f.PictureHashVersion,
            f.Id,
        });
        // A comparison reads every hash with its id, and nothing else: from this index alone, not the wide rows.
        entity.HasIndex(f => new { f.PictureHash, f.Id });
    }
}
