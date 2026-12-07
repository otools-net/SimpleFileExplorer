using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Libraries (tenants), accounts, groups, rights and the settings of libraries and users: one set for the whole
/// server, in the database of <c>ConnectionStrings:Sfe</c> next to the first library's index. A context of its own,
/// with its own migrations (<c>Data/AccessMigrations</c>), so that the other libraries' index databases don't carry it.
/// </summary>
public partial class AccessDbContext(DbContextOptions<AccessDbContext> options) : DbContext(options)
{
    /// <summary>The history of the access migrations, apart from the index's.</summary>
    public const string MigrationsHistoryTable = "__AccessMigrationsHistory";

    /// <summary>Longest account name.</summary>
    public const int MaxUserNameLength = 100;

    /// <summary>Longest right name.</summary>
    public const int MaxRightLength = 64;

    /// <summary>Longest setting key.</summary>
    public const int MaxSettingKeyLength = 200;

    /// <summary>Longest log category.</summary>
    public const int MaxLogCategoryLength = 256;

    /// <summary>Found by name before the model can be trusted (<see cref="Upgrades.InstalledVersion"/>).</summary>
    public const string ServerPropertiesTable = "ServerProperties";

    /// <summary>The libraries of the server.</summary>
    public DbSet<Tenant> Tenants => Set<Tenant>();

    /// <summary>The accounts.</summary>
    public DbSet<UserAccount> Users => Set<UserAccount>();

    /// <summary>The groups of a library.</summary>
    public DbSet<UserGroup> Groups => Set<UserGroup>();

    /// <summary>Which accounts are in which groups.</summary>
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    /// <summary>The rights each group has.</summary>
    public DbSet<GroupRight> GroupRights => Set<GroupRight>();

    /// <summary>Rights turned off for a whole library.</summary>
    public DbSet<TenantDisabledRight> TenantDisabledRights => Set<TenantDisabledRight>();

    /// <summary>Settings set for a library.</summary>
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();

    /// <summary>Settings set by an account.</summary>
    public DbSet<UserSetting> UserSettings => Set<UserSetting>();

    /// <summary>Facts about the install as a whole (the version that last set it up…).</summary>
    public DbSet<ServerProperty> ServerProperties => Set<ServerProperty>();

    /// <summary>The quick links of the sidebar.</summary>
    public DbSet<QuickLink> QuickLinks => Set<QuickLink>();

    /// <summary>The home folder of an account in a library.</summary>
    public DbSet<HomeFolder> HomeFolders => Set<HomeFolder>();

    /// <summary>Each account's storage limit and use, by library.</summary>
    public DbSet<StorageQuota> StorageQuotas => Set<StorageQuota>();

    /// <summary>The order each account keeps for some folders, by library.</summary>
    public DbSet<FolderOrder> FolderOrders => Set<FolderOrder>();

    /// <summary>The files an account opened lately.</summary>
    public DbSet<RecentFile> RecentFiles => Set<RecentFile>();

    /// <summary>Links given to external players, to list and revoke them.</summary>
    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();

    /// <summary>Sign-ins of accounts.</summary>
    public DbSet<UserSession> Sessions => Set<UserSession>();

    /// <summary>The accounts' second steps at sign-in.</summary>
    public DbSet<SecondStep> SecondSteps => Set<SecondStep>();

    /// <summary>The accounts of sign-in providers (single sign-on) linked to SFE accounts.</summary>
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    /// <summary>The passkeys of each account.</summary>
    public DbSet<Passkey> Passkeys => Set<Passkey>();

    /// <summary>Access rules of folders.</summary>
    public DbSet<FolderRule> FolderRules => Set<FolderRule>();

    /// <summary>The server's log.</summary>
    public DbSet<LogEntry> LogEntries => Set<LogEntry>();

    /// <summary>Connections to other storages.</summary>
    public DbSet<Connection> Connections => Set<Connection>();

    /// <summary>The libraries a server-level connection is offered to.</summary>
    public DbSet<ConnectionTenant> ConnectionTenants => Set<ConnectionTenant>();

    /// <summary>What each group may do in a connection.</summary>
    public DbSet<ConnectionGroup> ConnectionGroups => Set<ConnectionGroup>();

    /// <summary>Access rules of a connection's folders.</summary>
    public DbSet<ConnectionFolderRule> ConnectionFolderRules => Set<ConnectionFolderRule>();

    /// <summary>Personal access tokens: programs acting as an account.</summary>
    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();

    /// <summary>Links given out to people without an account (public shares).</summary>
    public DbSet<PublicShare> PublicShares => Set<PublicShare>();

    /// <summary>The files and folders of the public shares that give several.</summary>
    public DbSet<PublicShareItem> PublicShareItems => Set<PublicShareItem>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var dialect = ModelDialect.Of(Database);
        if (dialect.Schema is { } schema)
            modelBuilder.HasDefaultSchema(schema);

        ConfigureAccounts(modelBuilder, dialect);
        ConfigureGroups(modelBuilder, dialect);
        ConfigureSettings(modelBuilder);
        ConfigureUserTables(modelBuilder);
        ConfigureFolderRules(modelBuilder, dialect);
        ConfigureConnections(modelBuilder, dialect);
        ConfigureAccessTokens(modelBuilder);
        ConfigurePublicShares(modelBuilder);
        ConfigureWebhooks(modelBuilder);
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

    /// <summary>The check of a rule's principal: a group or an account, never both nor neither.</summary>
    private static string OnePrincipal(ModelDialect dialect)
    {
        var (group, user) = (dialect.Column("GroupId"), dialect.Column("UserId"));
        return $"({group} IS NULL AND {user} IS NOT NULL) OR ({group} IS NOT NULL AND {user} IS NULL)";
    }
}
