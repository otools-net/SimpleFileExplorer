using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The public shares and their items (see <see cref="AccessDbContext"/>).</summary>
public partial class AccessDbContext
{
    /// <summary>
    /// Public shares: found by their lookup, listed by owner and by space (newest first, paged by id), swept by expiry;
    /// removed by the database with their account or their space (two roots, no two paths to the table), their items
    /// with them.
    /// </summary>
    private static void ConfigurePublicShares(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PublicShare>(entity =>
        {
            entity.ToTable("PublicShares");
            entity.Property(s => s.Kind).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(s => s.Path).HasMaxLength(SfeDbContext.MaxPathLength);
            entity.Property(s => s.Label).HasMaxLength(PublicShare.MaxLabelLength);
            entity.Property(s => s.Lookup).HasMaxLength(PublicShare.LookupLength).IsUnicode(false).IsRequired();
            entity.Property(s => s.SecretHash).HasMaxLength(PublicShare.HashLength).IsRequired();
            entity.Property(s => s.EndReason).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.HasIndex(s => s.Lookup).IsUnique();
            entity.HasIndex(s => new { s.UserId, s.Id });
            entity.HasIndex(s => new { s.TenantId, s.Id });
            entity.HasIndex(s => s.Expires);
            entity.HasIndex(s => new { s.TenantId, s.CollectionId });
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PublicShareItem>(entity =>
        {
            entity.ToTable("PublicShareItems");
            entity.HasKey(i => new { i.ShareId, i.Position });
            entity.Property(i => i.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.HasOne<PublicShare>().WithMany().HasForeignKey(i => i.ShareId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
