using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The tables of collections (agents/docs/features/collections.md): <see cref="Collection"/>, its
/// <see cref="CollectionItem"/>s, and those kept for missing files (<see cref="MissingFileCollectionItem"/>). New in
/// 2.1: an existing SQLite index gets them from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class CollectionModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Collection>(entity =>
        {
            entity.ToTable("Collections");
            entity.Property(c => c.Name).IsRequired().HasMaxLength(Collection.MaxNameLength);
            // An account's own collections (the list, its cap, the cleanup when it goes); the shared ones of the
            // others.
            entity.HasIndex(c => c.OwnerId);
            entity.HasIndex(c => c.Shared);
        });

        modelBuilder.Entity<CollectionItem>(entity =>
        {
            entity.ToTable("CollectionItems");
            // A file is once in a collection.
            entity.HasKey(i => new { i.CollectionId, i.FileId });
            // The collection's pages, in order (keyset: position, then file).
            entity.HasIndex(i => new { i.CollectionId, i.Position });
            // The collections of a file: the cascade when it goes, a missing file's record.
            entity.HasIndex(i => i.FileId);
            entity
                .HasOne(i => i.Collection)
                .WithMany(c => c.Items)
                .HasForeignKey(i => i.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(i => i.File)
                .WithMany(f => f.CollectionItems)
                .HasForeignKey(i => i.FileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MissingFileCollectionItem>(entity =>
        {
            entity.ToTable("MissingFileCollectionItems");
            entity.HasKey(i => new { i.MissingFileId, i.CollectionId });
            entity.HasIndex(i => i.CollectionId);
            entity
                .HasOne(i => i.MissingFile)
                .WithMany(m => m.CollectionItems)
                .HasForeignKey(i => i.MissingFileId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(i => i.Collection)
                .WithMany()
                .HasForeignKey(i => i.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
