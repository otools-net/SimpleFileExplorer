using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The tables each account has its own rows in (see <see cref="AccessDbContext"/>).</summary>
public partial class AccessDbContext
{
    /// <summary>
    /// Each user's quick links, home folder, folder orders and recent files, by library; sessions, second steps,
    /// passkeys, providers' accounts and links.
    /// </summary>
    private static void ConfigureUserTables(ModelBuilder modelBuilder)
    {
        ConfigureQuickLinks(modelBuilder);
        ConfigureHomeFolders(modelBuilder);
        ConfigureStorageQuotas(modelBuilder);
        ConfigureFolderOrders(modelBuilder);
        ConfigureSecondSteps(modelBuilder);
        ConfigureSessions(modelBuilder);
        ConfigureExternalLogins(modelBuilder);
        ConfigurePasskeys(modelBuilder);
        ConfigureShareLinks(modelBuilder);
        ConfigureRecentFiles(modelBuilder);
    }

    /// <summary>Each user's quick links, by library.</summary>
    private static void ConfigureQuickLinks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuickLink>(entity =>
        {
            entity.ToTable("QuickLinks");
            entity.Property(l => l.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(l => l.Query).HasMaxLength(SearchQuery.MaxLength);
            entity.Property(l => l.Name).HasMaxLength(QuickLink.MaxNameLength);
            entity.Property(l => l.Sort).HasMaxLength(20);
            // Not unique: paths compare as the host file system does (case-sensitive on Linux), which SQL Server's
            // collation doesn't; QuickLinkService keeps one row per path (search links aside).
            entity.HasIndex(l => new { l.UserId, l.TenantId });
            entity.HasIndex(l => l.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(l => l.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Each user's home folder, by library.</summary>
    private static void ConfigureHomeFolders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HomeFolder>(entity =>
        {
            entity.ToTable("HomeFolders");
            entity.HasKey(h => new { h.UserId, h.TenantId });
            entity.Property(h => h.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.HasIndex(h => h.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(h => h.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(h => h.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Each user's storage limit and use, by library.</summary>
    private static void ConfigureStorageQuotas(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StorageQuota>(entity =>
        {
            entity.ToTable("StorageQuotas");
            entity.HasKey(q => new { q.UserId, q.TenantId });
            entity.Property(q => q.CountedPath).HasMaxLength(SfeDbContext.MaxPathLength);
            entity.HasIndex(q => q.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(q => q.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(q => q.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The order each user keeps for some folders, by library.</summary>
    private static void ConfigureFolderOrders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FolderOrder>(entity =>
        {
            entity.ToTable("FolderOrders");
            entity.Property(o => o.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(o => o.Sort).HasMaxLength(16).IsRequired();
            // Not unique, as quick links: FolderOrderService keeps one row per path as the host compares them.
            entity.HasIndex(o => new { o.UserId, o.TenantId });
            entity.HasIndex(o => o.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(o => o.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Each account's second step of sign-in.</summary>
    private static void ConfigureSecondSteps(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SecondStep>(entity =>
        {
            entity.ToTable("SecondSteps");
            entity.HasKey(s => s.UserId);
            entity.Property(s => s.Secret).HasMaxLength(2000).IsRequired();
            entity.Property(s => s.RecoveryCodes).HasMaxLength(1000).IsRequired();
            entity
                .HasOne<UserAccount>()
                .WithOne()
                .HasForeignKey<SecondStep>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The signed-in sessions of each account.</summary>
    private static void ConfigureSessions(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("Sessions");
            entity.Property(s => s.Id).HasMaxLength(32);
            entity.Property(s => s.Address).HasMaxLength(64);
            entity.Property(s => s.Browser).HasMaxLength(100);
            // An account's sessions, the newest used first; the sweep by last use.
            entity.HasIndex(s => new { s.UserId, s.LastUsed });
            entity.HasIndex(s => s.LastUsed);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The accounts of sign-in providers linked to each account (single sign-on).</summary>
    private static void ConfigureExternalLogins(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            entity.ToTable("ExternalLogins");
            entity.Property(l => l.Source).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(l => l.Key).HasMaxLength(64).IsUnicode(false).IsRequired();
            entity.Property(l => l.Issuer).HasMaxLength(SingleSignOnOptions.MaxIssuerLength).IsRequired();
            entity.Property(l => l.Subject).HasMaxLength(ExternalLogin.MaxSubjectLength).IsRequired();
            // A provider's person is found by its key; an account's links, to list or remove them.
            entity.HasIndex(l => l.Key).IsUnique();
            entity.HasIndex(l => l.UserId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The passkeys of each account.</summary>
    private static void ConfigurePasskeys(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Passkey>(entity =>
        {
            entity.ToTable("Passkeys");
            entity.Property(p => p.Key).HasMaxLength(64).IsUnicode(false).IsRequired();
            entity.Property(p => p.CredentialId).HasMaxLength(Passkey.MaxCredentialIdLength).IsRequired();
            entity.Property(p => p.PublicKey).HasMaxLength(Passkey.MaxPublicKeyLength).IsRequired();
            entity.Property(p => p.UserHandle).HasMaxLength(Passkey.MaxUserHandleLength).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(Passkey.MaxNameLength).IsRequired();
            entity.Property(p => p.Transports).HasMaxLength(100).IsUnicode(false);
            // A credential is found by its key at sign-in; an account's passkeys, to list them.
            entity.HasIndex(p => p.Key).IsUnique();
            entity.HasIndex(p => p.UserId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The links each user gave to files, by library.</summary>
    private static void ConfigureShareLinks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ShareLink>(entity =>
        {
            entity.ToTable("ShareLinks");
            entity.Property(l => l.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            // "Links I gave", newest first, paged by id; the sweep by expiry.
            entity.HasIndex(l => new { l.UserId, l.Id });
            entity.HasIndex(l => l.Expires);
            entity.HasIndex(l => l.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(l => l.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Each user's files opened last, by library.</summary>
    private static void ConfigureRecentFiles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RecentFile>(entity =>
        {
            entity.ToTable("RecentFiles");
            entity.Property(r => r.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            // Not unique, as quick links: RecentFileService keeps one row per path as the host compares them.
            entity.HasIndex(r => new
            {
                r.UserId,
                r.TenantId,
                r.OpenedAt,
            });
            entity.HasIndex(r => r.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
