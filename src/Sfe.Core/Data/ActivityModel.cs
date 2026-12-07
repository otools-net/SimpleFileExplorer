using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The table of the activity (agents/docs/features/activity.md): <see cref="ActivityEntry"/>. New in 2.1: an existing
/// SQLite index gets it from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class ActivityModel
{
    public static void Configure(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<ActivityEntry>(entity =>
        {
            entity.ToTable("ActivityEntries");
            entity.Property(a => a.Folder).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(a => a.FromFolder).HasMaxLength(SfeDbContext.MaxPathLength);
            entity.Property(a => a.Detail).HasMaxLength(ActivityEntry.MaxDetailLength);
            // Full paths compared as the index's: the tree of a folder is found as its files are.
            dialect.LibraryPath(entity.Property(a => a.Folder));
            dialect.LibraryPath(entity.Property(a => a.FromFolder!));
            // Pages of the whole space, newest first; of a folder and those below it; of one kind ("Recently added").
            entity.HasIndex(a => new { a.At, a.Id });
            entity.HasIndex(a => new { a.Folder, a.At });
            entity.HasIndex(a => new { a.Kind, a.At });
        });
    }
}
