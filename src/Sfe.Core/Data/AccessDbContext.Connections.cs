using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The tables of connections and who uses them (see <see cref="AccessDbContext"/>).</summary>
public partial class AccessDbContext
{
    /// <summary>
    /// Connections and who uses them. One cascade path only to each table (SQL Server refuses two): the database
    /// removes a connection with its owner or its library, and the rows of who uses one with their library or group.
    /// From a connection to those rows it does not cascade (<c>Tenants → Connections → ConnectionGroups</c> would
    /// meet <c>Tenants → Groups → ConnectionGroups</c>): <see cref="ConnectionService"/> loads them with the
    /// connection it removes, and EF deletes them with it. Only server-level connections have such rows from other
    /// libraries, and nothing removes those but that service.
    /// </summary>
    private static void ConfigureConnections(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        var (level, owner, tenant) = (dialect.Column("Level"), dialect.Column("OwnerId"), dialect.Column("TenantId"));
        modelBuilder.Entity<Connection>(entity =>
        {
            // Whose it is follows its level: an owner, a library, or neither.
            entity.ToTable("Connections", table =>
                table.HasCheckConstraint(
                    "CK_Connections_Level",
                    $"({level} = 'Account' AND {owner} IS NOT NULL AND {tenant} IS NULL)"
                        + $" OR ({level} = 'Library' AND {owner} IS NULL AND {tenant} IS NOT NULL)"
                        + $" OR ({level} = 'Server' AND {owner} IS NULL AND {tenant} IS NULL)"
                )
            );
            entity.Property(c => c.Kind).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(c => c.Name).HasMaxLength(200).IsRequired();
            entity.Property(c => c.Level).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(c => c.State).HasConversion<string>().HasMaxLength(24).IsUnicode(false);
            entity.Property(c => c.RootPath).HasMaxLength(RemotePaths.MaxPathLength).IsRequired();
            entity.Property(c => c.Account).HasMaxLength(400);
            entity.Property(c => c.AccountId).HasMaxLength(400);
            entity.HasIndex(c => c.OwnerId);
            entity.HasIndex(c => c.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConnectionTenant>(entity =>
        {
            entity.ToTable("ConnectionTenants");
            entity.HasKey(t => new { t.ConnectionId, t.TenantId });
            entity.HasIndex(t => t.TenantId);
            entity
                .HasOne(t => t.Connection)
                .WithMany(c => c.Tenants)
                .HasForeignKey(t => t.ConnectionId)
                .OnDelete(DeleteBehavior.ClientCascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConnectionGroup>(entity =>
        {
            entity.ToTable("ConnectionGroups");
            entity.HasKey(g => new { g.ConnectionId, g.GroupId });
            entity.Property(g => g.Level).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.HasIndex(g => g.GroupId);
            entity
                .HasOne(g => g.Connection)
                .WithMany(c => c.Groups)
                .HasForeignKey(g => g.ConnectionId)
                .OnDelete(DeleteBehavior.ClientCascade);
            entity.HasOne(g => g.Group).WithMany().HasForeignKey(g => g.GroupId).OnDelete(DeleteBehavior.Cascade);
        });
        ConfigureConnectionFolderRules(modelBuilder, dialect);
    }

    /// <summary>
    /// The folder rules of connections. The database removes them with their library or their account; not with
    /// their connection nor their group (a second cascade path from <c>Tenants</c>): <see cref="ConnectionService"/>
    /// and <see cref="Access.AccessService"/> delete them.
    /// </summary>
    private static void ConfigureConnectionFolderRules(ModelBuilder modelBuilder, ModelDialect dialect) =>
        modelBuilder.Entity<ConnectionFolderRule>(entity =>
        {
            // A rule is for a group or for an account, never both nor neither.
            entity.ToTable("ConnectionFolderRules", table =>
                table.HasCheckConstraint("CK_ConnectionFolderRules_Principal", OnePrincipal(dialect))
            );
            entity.Property(r => r.Path).HasMaxLength(RemotePaths.MaxPathLength).IsRequired();
            entity.Property(r => r.Level).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(r => r.ItemId).HasMaxLength(ConnectionFolderRule.MaxItemIdLength);
            entity.HasIndex(r => new { r.TenantId, r.ConnectionId });
            entity.HasIndex(r => r.ConnectionId);
            entity.HasIndex(r => r.GroupId);
            entity.HasIndex(r => r.UserId);
            entity
                .HasOne(r => r.Connection)
                .WithMany(c => c.Rules)
                .HasForeignKey(r => r.ConnectionId)
                .OnDelete(DeleteBehavior.ClientCascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.Group).WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.ClientCascade);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });
}
