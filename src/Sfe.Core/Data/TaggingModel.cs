using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Tagging tables. Links between tags never cascade (SQL Server rejects multiple cascade paths):
/// <see cref="TagService"/> removes them before deleting a tag.
/// </summary>
internal static class TaggingModel
{
    public static void Configure(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        ConfigureTags(modelBuilder, dialect);
        ConfigureTagUses(modelBuilder, dialect);
    }

    /// <summary>The tags themselves, their aliases and their parents, with the built-in ones as seed data.</summary>
    private static void ConfigureTags(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<Tag>(entity =>
        {
            entity.ToTable("TagDefinitions");
            entity.Property(t => t.Name).HasMaxLength(SfeDbContext.MaxTagNameLength).IsRequired();
            entity.Property(t => t.Shorthand).HasMaxLength(SfeDbContext.MaxTagNameLength);
            entity.Property(t => t.Color).HasMaxLength(32).IsUnicode(false);
            entity.HasIndex(t => t.Name);
            entity
                .HasOne(t => t.Disambiguation)
                .WithMany()
                .HasForeignKey(t => t.DisambiguationId)
                .OnDelete(DeleteBehavior.NoAction);
            dialect.CaseInsensitive(entity.Property(t => t.Name));
            dialect.CaseInsensitive(entity.Property(t => t.Shorthand));

            entity.HasData(BuiltInTags.Tags);
        });

        modelBuilder.Entity<TagAlias>(entity =>
        {
            entity.ToTable("TagAliases");
            entity.Property(a => a.Name).HasMaxLength(SfeDbContext.MaxTagNameLength).IsRequired();
            entity.HasIndex(a => a.Name);
            entity
                .HasOne(a => a.Tag)
                .WithMany(t => t.Aliases)
                .HasForeignKey(a => a.TagId)
                .OnDelete(DeleteBehavior.Cascade);
            dialect.CaseInsensitive(entity.Property(a => a.Name));

            entity.HasData(BuiltInTags.Aliases);
        });

        modelBuilder.Entity<TagParent>(entity =>
        {
            entity.ToTable("TagParents");
            entity.HasKey(p => new { p.ParentId, p.ChildId });
            entity.HasIndex(p => p.ChildId);
            entity
                .HasOne(p => p.Parent)
                .WithMany(t => t.ChildLinks)
                .HasForeignKey(p => p.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
            entity
                .HasOne(p => p.Child)
                .WithMany(t => t.ParentLinks)
                .HasForeignKey(p => p.ChildId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasData(BuiltInTags.Parents);
        });
    }

    /// <summary>Where tags are used: on files, as folder defaults, and when each was last searched or seen.</summary>
    private static void ConfigureTagUses(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<FileTag>(entity =>
        {
            entity.ToTable("FileTags");
            entity.HasKey(l => new { l.FileId, l.TagId });
            entity.HasIndex(l => l.TagId);
            entity
                .HasOne(l => l.File)
                .WithMany(f => f.TagLinks)
                .HasForeignKey(l => l.FileId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(l => l.Tag)
                .WithMany(t => t.FileLinks)
                .HasForeignKey(l => l.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // A few rows per library, read whole into memory (FolderDefaultTags). New since 1.81: an existing SQLite index
        // gets the table from DatabaseInitializer.
        modelBuilder.Entity<FolderDefaultTag>(entity =>
        {
            entity.ToTable("FolderDefaultTags");
            entity.Property(d => d.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.HasIndex(d => new { d.Path, d.TagId }).IsUnique();
            entity.HasIndex(d => d.TagId);
            entity.HasOne(d => d.Tag).WithMany().HasForeignKey(d => d.TagId).OnDelete(DeleteBehavior.Cascade);
            dialect.LibraryPath(entity.Property(d => d.Path));
        });

        // A table of its own rather than columns on TagDefinitions: an existing SQLite index can be given missing
        // tables (DatabaseInitializer), not missing columns.
        modelBuilder.Entity<TagActivity>(entity =>
        {
            entity.ToTable("TagActivity");
            entity.HasKey(a => a.TagId);
            entity.HasIndex(a => a.LastSearchedAt);
            entity.HasIndex(a => a.LastViewedAt);
            entity
                .HasOne(a => a.Tag)
                .WithOne(t => t.Activity)
                .HasForeignKey<TagActivity>(a => a.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
