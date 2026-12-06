using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The tables of each account's favourites in a library's database: <see cref="FileMark"/>, and those kept for missing
/// files (<see cref="MissingFileFavourite"/>) and in the trash (<see cref="TrashFavourite"/>). New since 2.1: an
/// existing SQLite index gets them from <see cref="DatabaseSchema"/>. Also how far each account played a file
/// (<see cref="PlaybackState"/>, new in 2.1 too).
/// </summary>
internal static class FileMarkModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        ConfigureFavourites(modelBuilder);
        ConfigureKeptFavourites(modelBuilder);
        ConfigurePlayback(modelBuilder);
    }

    private static void ConfigurePlayback(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlaybackState>(entity =>
        {
            entity.ToTable("PlaybackStates");
            // One row per file and account; the search watched:yes looks a file's up.
            entity.HasKey(p => new { p.FileId, p.UserId });
            // An account's rows, latest first: for when the account goes, and a "continue watching" list.
            entity.HasIndex(p => new { p.UserId, p.UpdatedAt });
            entity.Property(p => p.Place).HasMaxLength(PlaybackState.MaxPlaceLength);
            entity
                .HasOne(p => p.File)
                .WithMany(f => f.PlaybackStates)
                .HasForeignKey(p => p.FileId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureFavourites(ModelBuilder modelBuilder)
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

    /// <summary>
    /// The favourites of files kept as missing or in the trash, by account too: they go with their missing file or
    /// trash entry, and with the account (agents/docs/features/favourites-and-ratings.md).
    /// </summary>
    private static void ConfigureKeptFavourites(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MissingFileFavourite>(entity =>
        {
            entity.ToTable("MissingFileFavourites");
            entity.HasKey(f => new { f.MissingFileId, f.UserId });
            entity.HasIndex(f => f.UserId);
            entity
                .HasOne(f => f.MissingFile)
                .WithMany(m => m.Favourites)
                .HasForeignKey(f => f.MissingFileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrashFavourite>(entity =>
        {
            entity.ToTable("TrashFavourites");
            entity.Property(f => f.Path).IsRequired();
            entity.HasIndex(f => f.TrashEntryId);
            entity.HasIndex(f => f.UserId);
            entity
                .HasOne(f => f.Entry)
                .WithMany(e => e.Favourites)
                .HasForeignKey(f => f.TrashEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
