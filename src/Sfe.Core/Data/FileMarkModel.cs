using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The table of each account's favourites in a library's database (<see cref="FileMark"/>). New since 2.1: an existing
/// SQLite index gets it from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class FileMarkModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FileMark>(entity =>
        {
            entity.ToTable("FileMarks");
            // One row per file and favourite account; the search fav:yes looks a file's up.
            entity.HasKey(m => new { m.FileId, m.UserId });
            // An account's favourites, for when the account goes.
            entity.HasIndex(m => m.UserId);
            entity
                .HasOne(m => m.File)
                .WithMany(f => f.Marks)
                .HasForeignKey(m => m.FileId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
