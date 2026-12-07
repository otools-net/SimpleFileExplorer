using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The tables of descriptions (agents/docs/features/descriptions.md): <see cref="FileNote"/>, and those kept for
/// missing files (<see cref="MissingFileNote"/>) and in the trash (<see cref="TrashNote"/>). New in 2.1: an existing
/// SQLite index gets them from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class FileNoteModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FileNote>(entity =>
        {
            entity.ToTable("FileNotes");
            // One per file: the key is the file's, so "desc:" and the listings look a file's up by it.
            entity.HasKey(n => n.FileId);
            entity.Property(n => n.Text).IsRequired().HasMaxLength(FileNote.MaxTextLength);
            entity
                .HasOne(n => n.File)
                .WithOne(f => f.Note)
                .HasForeignKey<FileNote>(n => n.FileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MissingFileNote>(entity =>
        {
            entity.ToTable("MissingFileNotes");
            entity.HasKey(n => n.MissingFileId);
            entity.Property(n => n.Text).IsRequired().HasMaxLength(FileNote.MaxTextLength);
            entity
                .HasOne(n => n.MissingFile)
                .WithOne(m => m.Note)
                .HasForeignKey<MissingFileNote>(n => n.MissingFileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrashNote>(entity =>
        {
            entity.ToTable("TrashNotes");
            entity.Property(n => n.Path).IsRequired();
            entity.Property(n => n.Text).IsRequired().HasMaxLength(FileNote.MaxTextLength);
            entity.HasIndex(n => n.TrashEntryId);
            entity
                .HasOne(n => n.Entry)
                .WithMany(e => e.Notes)
                .HasForeignKey(n => n.TrashEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
