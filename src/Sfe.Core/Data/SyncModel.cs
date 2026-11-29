using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The tables of saved sync jobs in a library's database (<see cref="SyncJob"/>, <see cref="SyncRecord"/>). New since
/// 2.0: an existing SQLite index gets them from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class SyncModel
{
    public const int MaxNameLength = 100;

    /// <summary>The longest list of name patterns kept, lines joined.</summary>
    public const int MaxExclusionsLength = 4000;

    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SyncJob>(entity =>
        {
            entity.ToTable("SyncJobs");
            entity.Property(j => j.Name).HasMaxLength(MaxNameLength).IsRequired();
            entity.Property(j => j.SourcePath).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(j => j.TargetPath).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(j => j.Mode).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(j => j.LastSummary).HasMaxLength(1000);
            entity.Property(j => j.Exclusions).HasMaxLength(MaxExclusionsLength);
        });

        modelBuilder.Entity<SyncRecord>(entity =>
        {
            entity.ToTable("SyncRecords");
            entity.Property(r => r.Folder).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(r => r.Name).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(r => r.SourceHash).HasMaxLength(RemoteIndexModel.MaxHashLength).IsUnicode(false);
            entity.Property(r => r.TargetHash).HasMaxLength(RemoteIndexModel.MaxHashLength).IsUnicode(false);
            // A run reads and writes the records of one folder at a time.
            entity.HasIndex(r => new { r.JobId, r.Folder });
            entity
                .HasOne(r => r.Job)
                .WithMany(j => j.Records)
                .HasForeignKey(r => r.JobId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
