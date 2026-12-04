using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The table of favourites and ratings in a library's database (<see cref="FileMark"/>). New since 2.1: an existing
/// SQLite index gets it from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class FileMarkModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FileMark>(entity =>
        {
            entity.ToTable("FileMarks");
            // One row per file and account; the searches of an account's marks (fav:, rating:) look a file's up.
            entity.HasKey(m => new { m.FileId, m.UserId });
            // The account's favourites, for the dashboard and when an account goes.
            entity.HasIndex(m => new { m.UserId, m.Favourite });
            entity
                .HasOne(m => m.File)
                .WithMany(f => f.Marks)
                .HasForeignKey(m => m.FileId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
