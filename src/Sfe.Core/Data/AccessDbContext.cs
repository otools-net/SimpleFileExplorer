using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Libraries (tenants), accounts, groups, rights and the settings of libraries and users: one set for the whole
/// server, in the database of <c>ConnectionStrings:Sfe</c> next to the first library's index. A context of its own,
/// with its own migrations (<c>Data/AccessMigrations</c>), so that the other libraries' index databases don't carry it.
/// </summary>
public class AccessDbContext(DbContextOptions<AccessDbContext> options) : DbContext(options)
{
    public const string MigrationsHistoryTable = "__AccessMigrationsHistory";
    public const int MaxUserNameLength = 100;
    public const int MaxRightLength = 64;
    public const int MaxSettingKeyLength = 200;
    public const int MaxLogCategoryLength = 256;

    /// <summary>Found by name before the model can be trusted (<see cref="Upgrades.InstalledVersion"/>).</summary>
    public const string ServerPropertiesTable = "ServerProperties";

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<UserGroup> Groups => Set<UserGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupRight> GroupRights => Set<GroupRight>();
    public DbSet<TenantDisabledRight> TenantDisabledRights => Set<TenantDisabledRight>();
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();
    public DbSet<UserSetting> UserSettings => Set<UserSetting>();
    public DbSet<ServerProperty> ServerProperties => Set<ServerProperty>();
    public DbSet<QuickLink> QuickLinks => Set<QuickLink>();
    public DbSet<HomeFolder> HomeFolders => Set<HomeFolder>();
    public DbSet<RecentFile> RecentFiles => Set<RecentFile>();
    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<SecondStep> SecondSteps => Set<SecondStep>();
    public DbSet<FolderRule> FolderRules => Set<FolderRule>();
    public DbSet<LogEntry> LogEntries => Set<LogEntry>();
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<ConnectionTenant> ConnectionTenants => Set<ConnectionTenant>();
    public DbSet<ConnectionGroup> ConnectionGroups => Set<ConnectionGroup>();
    public DbSet<ConnectionFolderRule> ConnectionFolderRules => Set<ConnectionFolderRule>();
    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var dialect = ModelDialect.Of(Database);
        if (dialect.Schema is { } schema)
            modelBuilder.HasDefaultSchema(schema);

        ConfigureAccounts(modelBuilder, dialect);
        ConfigureGroups(modelBuilder, dialect);
        ConfigureSettings(modelBuilder);
        ConfigureQuickLinks(modelBuilder);
        ConfigureFolderRules(modelBuilder, dialect);
        ConfigureConnections(modelBuilder, dialect);
        ConfigureAccessTokens(modelBuilder);
        ConfigureLog(modelBuilder);
        if (dialect.IsPostgres)
            PostgresDates.Configure(modelBuilder);
    }

    /// <summary>Libraries and accounts, each found by a name unique whatever its case.</summary>
    private static void ConfigureAccounts(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("Tenants");
            entity.Property(t => t.Slug).HasMaxLength(64).IsUnicode(false).IsRequired();
            entity.Property(t => t.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(t => t.Slug).IsUnique();
            dialect.CaseInsensitive(entity.Property(t => t.Slug));
        });

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users");
            entity.Property(u => u.UserName).HasMaxLength(MaxUserNameLength).IsRequired();
            entity.Property(u => u.DisplayName).HasMaxLength(200);
            entity.Property(u => u.Email).HasMaxLength(Mail.MailAddresses.MaxLength);
            entity.Property(u => u.Source).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(u => u.ExternalId).HasMaxLength(400);
            entity.Property(u => u.Kind).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(u => u.SecurityStamp).HasMaxLength(64).IsUnicode(false).IsRequired();
            // One account per name, whatever the case (SQL Server's default collation ignores it; SQLite and PostgreSQL
            // need a collation).
            entity.HasIndex(u => u.UserName).IsUnique();
            // A directory account is found again by the directory's own id, whatever its name has become.
            entity.HasIndex(u => new { u.Source, u.ExternalId }).IsUnique();
            dialect.CaseInsensitive(entity.Property(u => u.UserName));
        });
    }

    /// <summary>The groups of each library, their members and their rights.</summary>
    private static void ConfigureGroups(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<UserGroup>(entity =>
        {
            entity.ToTable("Groups");
            entity.Property(g => g.Name).HasMaxLength(100).IsRequired();
            entity.Property(g => g.BuiltIn).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(g => g.ExternalName).HasMaxLength(400);
            entity.Property(g => g.HomeFolder).HasMaxLength(SfeDbContext.MaxPathLength);
            entity.HasIndex(g => new { g.TenantId, g.Name }).IsUnique();
            entity
                .HasOne(g => g.Tenant)
                .WithMany(t => t.Groups)
                .HasForeignKey(g => g.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
            dialect.CaseInsensitive(entity.Property(g => g.Name));
        });

        modelBuilder.Entity<GroupMember>(entity =>
        {
            entity.ToTable("GroupMembers");
            entity.HasKey(m => new { m.GroupId, m.UserId });
            entity.HasIndex(m => m.UserId);
            entity
                .HasOne(m => m.Group)
                .WithMany(g => g.Members)
                .HasForeignKey(m => m.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(m => m.User)
                .WithMany(u => u.Groups)
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GroupRight>(entity =>
        {
            entity.ToTable("GroupRights");
            entity.HasKey(r => new { r.GroupId, r.Right });
            entity.Property(r => r.Right).HasMaxLength(MaxRightLength).IsUnicode(false);
            entity
                .HasOne(r => r.Group)
                .WithMany(g => g.Rights)
                .HasForeignKey(r => r.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// What each library and each user has set: the rights a library turns off, the settings of libraries and users,
    /// and the server's own properties.
    /// </summary>
    private static void ConfigureSettings(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TenantDisabledRight>(entity =>
        {
            entity.ToTable("TenantDisabledRights");
            entity.HasKey(r => new { r.TenantId, r.Right });
            entity.Property(r => r.Right).HasMaxLength(MaxRightLength).IsUnicode(false);
            entity
                .HasOne(r => r.Tenant)
                .WithMany(t => t.DisabledRights)
                .HasForeignKey(r => r.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantSetting>(entity =>
        {
            entity.ToTable("TenantSettings");
            entity.HasKey(s => new { s.TenantId, s.Key });
            entity.Property(s => s.Key).HasMaxLength(MaxSettingKeyLength).IsUnicode(false);
            entity.Property(s => s.Value).IsRequired();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserSetting>(entity =>
        {
            entity.ToTable("UserSettings");
            entity.HasKey(s => new { s.UserId, s.Key });
            entity.Property(s => s.Key).HasMaxLength(MaxSettingKeyLength).IsUnicode(false);
            entity.Property(s => s.Value).IsRequired();
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ServerProperty>(entity =>
        {
            entity.ToTable(ServerPropertiesTable);
            entity.HasKey(p => p.Key);
            entity.Property(p => p.Key).HasMaxLength(64).IsUnicode(false);
            entity.Property(p => p.Value).HasMaxLength(400).IsRequired();
        });
    }

    /// <summary>Each user's quick links, home folder and recent files, by library.</summary>
    private static void ConfigureQuickLinks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuickLink>(entity =>
        {
            entity.ToTable("QuickLinks");
            entity.Property(l => l.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            // Not unique: paths compare as the host file system does (case-sensitive on Linux), which SQL Server's
            // collation doesn't; QuickLinkService keeps one row per path.
            entity.HasIndex(l => new { l.UserId, l.TenantId });
            entity.HasIndex(l => l.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(l => l.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HomeFolder>(entity =>
        {
            entity.ToTable("HomeFolders");
            entity.HasKey(h => new { h.UserId, h.TenantId });
            entity.Property(h => h.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.HasIndex(h => h.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(h => h.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(h => h.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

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

    /// <summary>The rights given or taken on folders of a library, to a group or to an account.</summary>
    private static void ConfigureFolderRules(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<FolderRule>(entity =>
        {
            // A rule is for a group or for an account, never both nor neither.
            entity.ToTable("FolderRules", table =>
                table.HasCheckConstraint("CK_FolderRules_Principal", OnePrincipal(dialect))
            );
            entity.Property(r => r.Path).HasMaxLength(SfeDbContext.MaxPathLength).IsRequired();
            entity.Property(r => r.Level).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            // Not unique by path: paths compare as the host file system does (see QuickLinks); FolderRuleService keeps
            // one rule per principal and path.
            entity.HasIndex(r => r.TenantId);
            entity.HasIndex(r => r.GroupId);
            entity.HasIndex(r => r.UserId);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Cascade);
            // Tenants → Groups → FolderRules next to Tenants → FolderRules would be two cascade paths, which SQL
            // Server refuses: AccessService.DeleteGroupAsync deletes the group's rules itself.
            entity
                .HasOne(r => r.Group)
                .WithMany()
                .HasForeignKey(r => r.GroupId)
                .OnDelete(DeleteBehavior.ClientCascade);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>The server log's entries, kept until they expire.</summary>
    private static void ConfigureLog(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LogEntry>(entity =>
        {
            entity.ToTable("LogEntries");
            entity.Property(e => e.Category).HasMaxLength(MaxLogCategoryLength).IsUnicode(false).IsRequired();
            entity.Property(e => e.Message).IsRequired();
            // No foreign key: the entries of a deleted library stay until they expire.
            // Date ranges and the purge; the pages themselves go by Id (newest first).
            entity.HasIndex(e => e.Timestamp);
            entity.HasIndex(e => new { e.TenantId, e.Id });
        });
    }

    /// <summary>
    /// Personal access tokens: found by their lookup part, removed by the database with their account or the library
    /// they are limited to (two roots, no two paths to the table). Who revoked one is not a foreign key: a second path
    /// from the accounts.
    /// </summary>
    private static void ConfigureAccessTokens(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<AccessToken>(entity =>
        {
            entity.ToTable("AccessTokens");
            entity.Property(t => t.Name).HasMaxLength(AccessToken.MaxNameLength).IsRequired();
            entity.Property(t => t.Lookup).HasMaxLength(AccessToken.LookupLength).IsUnicode(false).IsRequired();
            entity.Property(t => t.Hash).HasMaxLength(AccessToken.HashLength).IsRequired();
            entity.Property(t => t.Prefix).HasMaxLength(AccessToken.MaxPrefixLength).IsUnicode(false).IsRequired();
            entity.Property(t => t.Rights).IsUnicode(false);
            entity.Property(t => t.Kind).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(t => t.ClientId).HasMaxLength(AccessToken.MaxClientIdLength);
            entity.Property(t => t.LastUsedFrom).HasMaxLength(AccessToken.MaxAddressLength).IsUnicode(false);
            entity.HasIndex(t => t.Lookup).IsUnique();
            entity.HasIndex(t => t.UserId);
            entity.HasIndex(t => t.TenantId);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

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

    /// <summary>The check of a rule's principal: a group or an account, never both nor neither.</summary>
    private static string OnePrincipal(ModelDialect dialect)
    {
        var (group, user) = (dialect.Column("GroupId"), dialect.Column("UserId"));
        return $"({group} IS NULL AND {user} IS NOT NULL) OR ({group} IS NOT NULL AND {user} IS NULL)";
    }
}
