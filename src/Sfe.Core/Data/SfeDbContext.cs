using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// File index: indexed folders and files, tags, and tagged files no longer found. On SQL Server the tables live in the
/// <c>SFE</c> schema, on PostgreSQL in <c>sfe</c>.
/// </summary>
public partial class SfeDbContext(DbContextOptions<SfeDbContext> options) : DbContext(options)
{
    /// <summary>The schema of the index's tables on SQL Server.</summary>
    public const string Schema = "SFE";

    /// <summary>Longest root-relative path the index and folder rules keep.</summary>
    public const int MaxPathLength = 260;

    /// <summary>Longest tag name.</summary>
    public const int MaxTagNameLength = 200;

    /// <summary>The indexed folders.</summary>
    public DbSet<DirectoryEntry> Directories => Set<DirectoryEntry>();

    /// <summary>The indexed files.</summary>
    public DbSet<FileEntry> Files => Set<FileEntry>();

    /// <summary>The tags.</summary>
    public DbSet<Tag> Tags => Set<Tag>();

    /// <summary>When each tag was last searched or viewed.</summary>
    public DbSet<TagActivity> TagActivity => Set<TagActivity>();

    /// <summary>Other names of tags.</summary>
    public DbSet<TagAlias> TagAliases => Set<TagAlias>();

    /// <summary>Which tags a tag inherits from.</summary>
    public DbSet<TagParent> TagParents => Set<TagParent>();

    /// <summary>The tags set on files.</summary>
    public DbSet<FileTag> FileTags => Set<FileTag>();

    /// <summary>The default tags of folders.</summary>
    public DbSet<FolderDefaultTag> FolderDefaultTags => Set<FolderDefaultTag>();

    /// <summary>Files with tags, a rating or favourites no longer found.</summary>
    public DbSet<MissingFile> MissingFiles => Set<MissingFile>();

    /// <summary>The tags those files had.</summary>
    public DbSet<MissingFileTag> MissingFileTags => Set<MissingFileTag>();

    /// <summary>The accounts that had those files among their favourites.</summary>
    public DbSet<MissingFileFavourite> MissingFileFavourites => Set<MissingFileFavourite>();

    /// <summary>When the tasks run.</summary>
    public DbSet<TaskSchedule> TaskSchedules => Set<TaskSchedule>();

    /// <summary>Past and running runs of tasks.</summary>
    public DbSet<TaskRun> TaskRuns => Set<TaskRun>();

    /// <summary>The files and folders in the trash.</summary>
    public DbSet<TrashEntry> TrashEntries => Set<TrashEntry>();

    /// <summary>The tags they had.</summary>
    public DbSet<TrashTag> TrashTags => Set<TrashTag>();

    /// <summary>The accounts that had their files among their favourites.</summary>
    public DbSet<TrashFavourite> TrashFavourites => Set<TrashFavourite>();

    /// <summary>The indexed folders of connections.</summary>
    public DbSet<RemoteDirectory> RemoteDirectories => Set<RemoteDirectory>();

    /// <summary>The indexed files of connections.</summary>
    public DbSet<RemoteFile> RemoteFiles => Set<RemoteFile>();

    /// <summary>The tags set on files of connections.</summary>
    public DbSet<RemoteFileTag> RemoteFileTags => Set<RemoteFileTag>();

    /// <summary>How far each connection's sync into the index is.</summary>
    public DbSet<RemoteIndexState> RemoteIndexes => Set<RemoteIndexState>();

    /// <summary>The favourites of each account.</summary>
    public DbSet<FileMark> FileMarks => Set<FileMark>();

    /// <summary>How far each account played each file.</summary>
    public DbSet<PlaybackState> PlaybackStates => Set<PlaybackState>();

    /// <summary>The collections (albums) of the space's accounts.</summary>
    public DbSet<Collection> Collections => Set<Collection>();

    /// <summary>The files of each collection, in order.</summary>
    public DbSet<CollectionItem> CollectionItems => Set<CollectionItem>();

    /// <summary>The collections that held missing files.</summary>
    public DbSet<MissingFileCollectionItem> MissingFileCollectionItems => Set<MissingFileCollectionItem>();

    /// <summary>The descriptions of files.</summary>
    public DbSet<FileNote> FileNotes => Set<FileNote>();

    /// <summary>The descriptions of missing files.</summary>
    public DbSet<MissingFileNote> MissingFileNotes => Set<MissingFileNote>();

    /// <summary>The descriptions of files in the trash.</summary>
    public DbSet<TrashNote> TrashNotes => Set<TrashNote>();

    /// <summary>The saved sync jobs.</summary>
    public DbSet<SyncJob> SyncJobs => Set<SyncJob>();

    /// <summary>What sync jobs wrote at their targets, file by file.</summary>
    public DbSet<SyncRecord> SyncRecords => Set<SyncRecord>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var dialect = ModelDialect.Of(Database);
        if (dialect.Schema is { } schema)
            modelBuilder.HasDefaultSchema(schema);

        modelBuilder.Entity<DirectoryEntry>(entity =>
        {
            entity.ToTable("Directories");
            ConfigureEntry(entity, dialect);
            entity
                .HasOne(d => d.Parent)
                .WithMany(d => d.Directories)
                .HasForeignKey(d => d.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<FileEntry>(entity =>
        {
            entity.ToTable("Files");
            ConfigureEntry(entity, dialect);
            entity.Property(f => f.Sha1).HasMaxLength(40).IsUnicode(false);
            entity.HasIndex(f => f.Sha1);
            // Duplicate groups (DuplicateFinder): grouping by size and fingerprint, biggest first, reads this index
            // alone. An existing SQLite index gets it from DatabaseInitializer.
            entity.HasIndex(f => new { f.Size, f.Sha1 });
            // "e:mp4" searches. SQL Server cannot index NVARCHAR(MAX); an extension is never longer than the path it
            // ends. An existing SQLite index gets the index from DatabaseInitializer.
            entity.Property(f => f.Extension).HasMaxLength(MaxPathLength);
            entity.HasIndex(f => f.Extension);
            // Search results sorted by date (FileSearchService). An existing SQLite index gets it from
            // DatabaseInitializer.
            entity.HasIndex(f => f.LastWriteTime);
            // Search results sorted by duration or resolution. Virtual (not stored) because SQLite can only add a
            // virtual generated column to an existing table (DatabaseInitializer); bigint so that no odd header
            // overflows an int on SQL Server.
            entity.HasIndex(f => f.Duration);
            dialect.Pixels(entity.Property(f => f.Pixels));
            entity.HasIndex(f => f.Pixels);
            ConfigureMediaColumns(entity, dialect);
            entity
                .HasOne(f => f.Directory)
                .WithMany(d => d.Files)
                .HasForeignKey(f => f.DirectoryId)
                .OnDelete(DeleteBehavior.Cascade);
            dialect.CaseInsensitive(entity.Property(f => f.Extension));
        });

        ConfigureTagging(modelBuilder, dialect);
        ConfigureMissingFiles(modelBuilder, dialect);
        ConfigureTrash(modelBuilder);
        ConfigureTasks(modelBuilder);
        RemoteIndexModel.Configure(modelBuilder, dialect);
        SyncModel.Configure(modelBuilder);
        FileMarkModel.Configure(modelBuilder);
        CollectionModel.Configure(modelBuilder);
        FileNoteModel.Configure(modelBuilder);
        ActivityModel.Configure(modelBuilder, dialect);
        VideoMarkerModel.Configure(modelBuilder);
        if (dialect.IsPostgres)
            PostgresDates.Configure(modelBuilder);
    }

    /// <summary>
    /// The columns that scans and tasks read from the files' content: rating, photo details, picture hashes and music
    /// tags.
    /// </summary>
    private static void ConfigureMediaColumns(EntityTypeBuilder<FileEntry> entity, ModelDialect dialect)
    {
        // Search results sorted by rating; the rated files only, through the index (rating:4). An existing SQLite
        // index gets the column and the index from DatabaseInitializer.
        entity.HasIndex(f => f.Rating);
        PhotoDetailsModel.Configure(entity, dialect);
        PictureHashModel.Configure(entity);
        MusicTagsModel.Configure(entity, dialect);
    }

    /// <summary>
    /// Schedules and run history of the background tasks. Enums are stored by name, readable in the table.
    /// </summary>
    private static void ConfigureTasks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskSchedule>(entity =>
        {
            entity.ToTable("TaskSchedules");
            entity.Property(s => s.Task).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
            entity.Property(s => s.Kind).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
            entity.Property(s => s.Path).HasMaxLength(MaxPathLength);
        });

        modelBuilder.Entity<TaskRun>(entity =>
        {
            entity.ToTable("TaskRuns");
            entity.Property(r => r.Task).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
            entity.Property(r => r.Trigger).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
            entity.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(32).IsUnicode(false);
            entity.Property(r => r.Path).HasMaxLength(MaxPathLength);
            entity.Property(r => r.Summary).HasMaxLength(1000);
            // The history filtered by task, newest first; the purge of old runs.
            entity.HasIndex(r => new { r.Task, r.Id });
            entity.HasIndex(r => r.Started);
        });
    }

    /// <summary>
    /// Files and folders deleted to the trash, with the tags of their files (see <see cref="TrashEntry"/>).
    /// </summary>
    private static void ConfigureTrash(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrashEntry>(entity =>
        {
            entity.ToTable("TrashEntries");
            // Not indexed: no length limit (a folder that was never indexed can have a longer path).
            entity.Property(t => t.Path).IsRequired();
            entity.Property(t => t.Name).HasMaxLength(MaxPathLength).IsRequired();
            entity.Property(t => t.DeletedBy).HasMaxLength(200);
            entity.Property(t => t.Location).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            entity.Property(t => t.Folder).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(t => t.Kind).HasConversion<string>().HasMaxLength(24).IsUnicode(false);
            // Newest first, and the purge of the oldest.
            entity.HasIndex(t => t.DeletedAt);
        });

        modelBuilder.Entity<TrashTag>(entity =>
        {
            entity.ToTable("TrashTags");
            entity.Property(t => t.Path).IsRequired();
            entity.HasIndex(t => t.TrashEntryId);
            entity.HasIndex(t => t.TagId);
            entity
                .HasOne(t => t.Entry)
                .WithMany(e => e.Tags)
                .HasForeignKey(t => t.TrashEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(t => t.Tag).WithMany().HasForeignKey(t => t.TagId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Tagged files no longer found by a scan, kept for relinking (see <see cref="MissingFile"/>).</summary>
    private static void ConfigureMissingFiles(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<MissingFile>(entity =>
        {
            entity.ToTable("MissingFiles");
            // Not unique: a file can go missing, and another one later go missing from the same place.
            entity.Property(m => m.FullName).HasMaxLength(MaxPathLength).IsRequired();
            entity.Property(m => m.Name).HasMaxLength(MaxPathLength).IsRequired();
            entity.Property(m => m.Extension).HasMaxLength(MaxPathLength);
            entity.Property(m => m.Sha1).HasMaxLength(40).IsUnicode(false);
            entity.HasIndex(m => m.FullName);
            entity.HasIndex(m => m.MissingSince);
            dialect.LibraryPath(entity.Property(m => m.FullName));
            dialect.CaseInsensitive(entity.Property(m => m.Name));
            dialect.CaseInsensitive(entity.Property(m => m.Extension));
        });

        modelBuilder.Entity<MissingFileTag>(entity =>
        {
            entity.ToTable("MissingFileTags");
            entity.HasKey(l => new { l.MissingFileId, l.TagId });
            entity.HasIndex(l => l.TagId);
            entity
                .HasOne(l => l.MissingFile)
                .WithMany(m => m.TagLinks)
                .HasForeignKey(l => l.MissingFileId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(l => l.Tag).WithMany().HasForeignKey(l => l.TagId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// Tagging tables. Links between tags never cascade (SQL Server rejects multiple cascade paths):
    /// <see cref="Tagging.TagService"/> removes them before deleting a tag.
    /// </summary>
    private static void ConfigureTagging(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        ConfigureTags(modelBuilder, dialect);
        ConfigureTagUses(modelBuilder, dialect);
    }

    /// <summary>The tags themselves, their aliases and their parents, with the built-in ones as seed data.</summary>
    private static void ConfigureTags(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<Tag>(entity =>
        {
            entity.ToTable("TagDefinitions");
            entity.Property(t => t.Name).HasMaxLength(MaxTagNameLength).IsRequired();
            entity.Property(t => t.Shorthand).HasMaxLength(MaxTagNameLength);
            entity.Property(t => t.Color).HasMaxLength(32).IsUnicode(false);
            entity.HasIndex(t => t.Name);
            entity
                .HasOne(t => t.Disambiguation)
                .WithMany()
                .HasForeignKey(t => t.DisambiguationId)
                .OnDelete(DeleteBehavior.NoAction);
            dialect.CaseInsensitive(entity.Property(t => t.Name));
            dialect.CaseInsensitive(entity.Property(t => t.Shorthand));

            entity.HasData(BuiltInTags.Tags);
        });

        modelBuilder.Entity<TagAlias>(entity =>
        {
            entity.ToTable("TagAliases");
            entity.Property(a => a.Name).HasMaxLength(MaxTagNameLength).IsRequired();
            entity.HasIndex(a => a.Name);
            entity
                .HasOne(a => a.Tag)
                .WithMany(t => t.Aliases)
                .HasForeignKey(a => a.TagId)
                .OnDelete(DeleteBehavior.Cascade);
            dialect.CaseInsensitive(entity.Property(a => a.Name));

            entity.HasData(BuiltInTags.Aliases);
        });

        modelBuilder.Entity<TagParent>(entity =>
        {
            entity.ToTable("TagParents");
            entity.HasKey(p => new { p.ParentId, p.ChildId });
            entity.HasIndex(p => p.ChildId);
            entity
                .HasOne(p => p.Parent)
                .WithMany(t => t.ChildLinks)
                .HasForeignKey(p => p.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
            entity
                .HasOne(p => p.Child)
                .WithMany(t => t.ParentLinks)
                .HasForeignKey(p => p.ChildId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasData(BuiltInTags.Parents);
        });
    }

    /// <summary>Where tags are used: on files, as folder defaults, and when each was last searched or seen.</summary>
    private static void ConfigureTagUses(ModelBuilder modelBuilder, ModelDialect dialect)
    {
        modelBuilder.Entity<FileTag>(entity =>
        {
            entity.ToTable("FileTags");
            entity.HasKey(l => new { l.FileId, l.TagId });
            entity.HasIndex(l => l.TagId);
            entity
                .HasOne(l => l.File)
                .WithMany(f => f.TagLinks)
                .HasForeignKey(l => l.FileId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(l => l.Tag)
                .WithMany(t => t.FileLinks)
                .HasForeignKey(l => l.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // A few rows per library, read whole into memory (FolderDefaultTags). New since 1.81: an existing SQLite index
        // gets the table from DatabaseInitializer.
        modelBuilder.Entity<FolderDefaultTag>(entity =>
        {
            entity.ToTable("FolderDefaultTags");
            entity.Property(d => d.Path).HasMaxLength(MaxPathLength).IsRequired();
            entity.HasIndex(d => new { d.Path, d.TagId }).IsUnique();
            entity.HasIndex(d => d.TagId);
            entity.HasOne(d => d.Tag).WithMany().HasForeignKey(d => d.TagId).OnDelete(DeleteBehavior.Cascade);
            dialect.LibraryPath(entity.Property(d => d.Path));
        });

        // A table of its own rather than columns on TagDefinitions: an existing SQLite index can be given missing
        // tables (DatabaseInitializer), not missing columns.
        modelBuilder.Entity<TagActivity>(entity =>
        {
            entity.ToTable("TagActivity");
            entity.HasKey(a => a.TagId);
            entity.HasIndex(a => a.LastSearchedAt);
            entity.HasIndex(a => a.LastViewedAt);
            entity
                .HasOne(a => a.Tag)
                .WithOne(t => t.Activity)
                .HasForeignKey<TagActivity>(a => a.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureEntry<T>(EntityTypeBuilder<T> entity, ModelDialect dialect)
        where T : IndexEntry
    {
        entity.Property(e => e.FullName).HasMaxLength(MaxPathLength).IsRequired();
        entity.Property(e => e.Name).HasMaxLength(MaxPathLength).IsRequired();
        entity.HasIndex(e => e.FullName).IsUnique();
        entity.HasIndex(e => e.Name);

        // Names are matched case-insensitively, like SQL Server's default collation does. Full paths are the
        // unique key, so they follow the file system: on Linux "a.jpg" and "A.jpg" are two different files.
        dialect.LibraryPath(entity.Property(e => e.FullName));
        dialect.CaseInsensitive(entity.Property(e => e.Name));
    }

    /// <summary>
    /// Longest path the index can store, or null when unlimited. SQL Server columns are NVARCHAR(260) (indexed
    /// strings need a length), PostgreSQL's varchar(260); SQLite does not enforce one.
    /// </summary>
    public int? PathLengthLimit => Database.IsSqlite() ? null : MaxPathLength;
}
