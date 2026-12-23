using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Editing;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.MovedPaths;
using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Files.TextFiles;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Files.Writing;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.KeepAlive;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Search.Facets;
using Otools.Net.Sfe.Core.Search.Suggestions;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Streaming;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Timeline;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core;

/// <summary>Registers the Core's services.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>The connection string of the first library's index and of the accounts.</summary>
    public const string ConnectionStringName = "Sfe";

    /// <param name="services">The container.</param>
    /// <param name="configuration">The settings.</param>
    /// <param name="contentRootPath">
    /// Folder that relative paths in the settings (thumbnail cache, SQLite database, settings file) are resolved
    /// against; the current directory when null.
    /// </param>
    /// <param name="tenantId">The library these services work for; null = the first library (the
    /// configuration's).</param>
    public static IServiceCollection AddSfeCore(
        this IServiceCollection services,
        IConfiguration configuration,
        string? contentRootPath = null,
        int? tenantId = null
    )
    {
        var basePath = contentRootPath ?? Directory.GetCurrentDirectory();
        var configured = configuration.GetSection(SfeOptions.SectionName).Get<SfeOptions>() ?? new SfeOptions();
        ProviderApps.Read(configuration, configured);

        // Settings saved from the web client: applied over the configuration by level, the server's then the library's
        // (SettingLayers, registered by AddSfeAccess and handed to each library), and a save updates IOptionsMonitor.
        AddSettingsStore(services, configured, basePath);
        services.AddSingleton<IOptionsChangeTokenSource<SfeOptions>>(sp => sp.GetRequiredService<SettingsStore>());
        services.AddSingleton<IOptionsChangeTokenSource<SfeOptions>>(sp => sp.GetRequiredService<SettingLayers>());
        services.AddSingleton(new TenantBinding(tenantId));
        AddLibraryOptions(services, configuration, basePath);

        var provider = configured.Database.Provider;
        var connectionString = ConnectionStringOf(configuration, provider, contentRootPath);
        services.AddDbContextFactory<SfeDbContext>(options =>
            SfeDatabase.Configure(options, provider, connectionString)
        );

        AddIndexing(services);
        AddMedia(services);
        AddFiles(services);
        AddActivity(services);
        AddTasks(services);

        // The logs of the task runs: SFE's own entries from Debug up, whatever the configured levels (which apply to
        // the console and the other providers).
        services.AddSingleton<ILoggerProvider, TaskLogProvider>();
        services.Configure<LoggerFilterOptions>(options => options.AddFilter<TaskLogProvider>("Sfe", LogLevel.Debug));
        AddLegacyLogCategories(services);

        return services;
    }

    /// <summary>
    /// The library's <see cref="SfeOptions"/>: the configuration, its file type defaults, the saved settings over it
    /// (by level), and the thumbnail cache resolved against
    /// <paramref name="basePath"/>.
    /// </summary>
    private static void AddLibraryOptions(IServiceCollection services, IConfiguration configuration, string basePath) =>
        services
            .AddOptions<SfeOptions>()
            .Bind(configuration.GetSection(SfeOptions.SectionName))
            .PostConfigure(options => ProviderApps.Read(configuration, options))
            .PostConfigure(options =>
                options.FileTypes.ApplyDefaults(list =>
                    configuration.GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.FileTypes)}:{list}").Exists()
                )
            )
            .PostConfigure<IServiceProvider>(
                (options, sp) =>
                    sp.GetRequiredService<SettingLayers>()
                        .ApplyTo(options, sp.GetRequiredService<TenantBinding>().TenantId)
            )
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.Root),
                $"{SfeOptions.SectionName}:{nameof(SfeOptions.Root)} is required."
            )
            .PostConfigure(options =>
            {
                var cache = options.Thumbnails.CacheDirectory;
                if (!string.IsNullOrWhiteSpace(cache))
                    options.Thumbnails.CacheDirectory = ThumbnailOptions.ResolveCacheDirectory(cache, basePath);
            })
            .ValidateOnStart();

    /// <summary>
    /// The configured connection string, its SQLite file prepared (made absolute against
    /// <paramref name="contentRootPath"/>).
    /// </summary>
    internal static string ConnectionStringOf(
        IConfiguration configuration,
        DatabaseProvider provider,
        string? contentRootPath
    )
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");
        return provider == DatabaseProvider.Sqlite
            ? SfeDatabase.PrepareSqlite(connectionString, contentRootPath)
            : connectionString;
    }

    /// <summary>
    /// The library's paths, listings, search and scans; the public shares that end when scans or deletes find their
    /// targets gone.
    /// </summary>
    private static void AddIndexing(IServiceCollection services)
    {
        services.AddSingleton<Access.Sharing.LibraryShareEndings>();
        services.AddSingleton<LibraryPaths>();
        services.AddSingleton<MediaClassifier>();
        services.AddSingleton<LibraryBrowser>();
        services.AddSingleton<IndexedSubFolders>();
        services.AddSingleton<Library.Watching.FolderWatchers>();
        services.AddSingleton<SearchTermSettings>();
        services.AddSingleton<FileSearchService>();
        services.AddSingleton<SearchSuggestionService>();
        services.AddSingleton<SearchFacetService>();
        services.AddSingleton<TimelineCounts>();
        services.AddSingleton<TimelineService>();
        services.AddSingleton<MediaDimensions>();
        services.AddSingleton<Indexing.PhotoMetadata.PhotoDetailsReader>();
        services.AddSingleton<Indexing.PhotoMetadata.PhotoDetailsBackfill>();
        services.AddSingleton<Indexing.PhotoMetadata.PhotoDetailsTask>();
        services.AddSingleton<Indexing.Music.MusicTagsReader>();
        services.AddSingleton<Indexing.Music.MusicTagsBackfill>();
        services.AddSingleton<Indexing.Music.MusicTagsTask>();
        services.AddSingleton<Indexing.PictureHashes.PictureHashReader>();
        services.AddSingleton<Indexing.PictureHashes.PictureHashBackfill>();
        services.AddSingleton<Indexing.PictureHashes.PictureHashTask>();
        services.AddSingleton<FolderDefaultTags>();
        services.AddSingleton<DirectoryIndexer>();
        services.AddSingleton<ScanCoordinator>();
        services.AddSingleton<ListingIndexer>();
    }

    /// <summary>
    /// ffmpeg and what it makes: thumbnails, trickplay, video streams; the network folders kept awake; the tags.
    /// </summary>
    private static void AddMedia(IServiceCollection services)
    {
        services.AddSingleton<Ffmpeg>();
        // Shared by every library's services when the server hosts several (the host registers its own first).
        services.TryAddSingleton<FfmpegLimits>();
        services.AddSingleton<FfmpegDecoders>();
        services.AddSingleton<ThumbnailRenderer>();
        services.AddSingleton<ThumbnailService>();
        AddPictures(services);
        services.AddSingleton<TrickplayCache>();
        services.AddSingleton<TrickplayGenerator>();
        services.AddSingleton<TrickplayVideos>();
        services.AddSingleton<TrickplayService>();
        // Shared by every library (the application's instance, handed to each one), like FfmpegLimits.
        services.TryAddSingleton<VideoStreams>();
        services.AddSingleton<VideoStreamer>();
        services.AddSingleton<Videos.VideoTrackReader>();
        services.AddSingleton<Videos.SubtitleExtractor>();
        services.AddSingleton<Videos.VideoMarkerService>();
        services.AddSingleton<KeepAliveService>();
        services.AddSingleton<TagFileCounts>();
        services.AddSingleton<TagService>();
        services.AddSingleton<Marking.MarkTargets>();
        services.AddSingleton<Marking.FavouriteService>();
        services.AddSingleton<Marking.PlaybackService>();
        services.AddSingleton<Marking.ContinueList>();
        services.AddSingleton<Collections.CollectionStore>();
        services.AddSingleton<Collections.CollectionItemWriter>();
        services.AddSingleton<Collections.CollectionReader>();
        services.AddSingleton<Collections.CollectionFiles>();
        services.AddSingleton<Marking.AccountMarks>();
        services.AddSingleton<Marking.RatingService>();
        services.AddSingleton<Notes.FileNoteService>();
        services.AddSingleton<Notes.FileNoteViews>();
        services.AddSingleton<Marking.FavouriteCleanup>();
        services.AddSingleton<ScopeTagger>();
    }

    /// <summary>
    /// The space's activity: taken from the operations, written by the library's worker, read by pages.
    /// </summary>
    private static void AddActivity(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<Activity.ActivityRecorder>();
        services.AddSingleton<Activity.ActivityWriter>();
        services.AddSingleton<Activity.ActivityStore>();
    }

    /// <summary>HEIC and RAW pictures: what SFE takes out of them, and the pictures shown for them.</summary>
    private static void AddPictures(IServiceCollection services)
    {
        services.AddSingleton<Pictures.Raw.RawPreviews>();
        services.AddSingleton<Pictures.PictureDecoding>();
        services.AddSingleton<Pictures.ShownPictureRenderer>();
        services.AddSingleton<Pictures.ShownPictureCache>();
        services.AddSingleton<Pictures.ShownPictures>();
    }

    /// <summary>
    /// What changes the library's files: edits, the trash, move and copy jobs, transfers to connections, uploads,
    /// archives, properties.
    /// </summary>
    private static void AddFiles(IServiceCollection services)
    {
        services.AddSingleton<EditedImages>();
        services.AddSingleton<WorkFolder>();
        services.AddSingleton<IndexRowMoves>();
        services.AddSingleton<LibraryPathMoves>();
        services.AddSingleton<AccountPathMoves>();
        services.AddSingleton<PreviewCacheMoves>();
        services.AddSingleton<PathMoves>();
        AddTrash(services);
        services.AddSingleton<PreviousVersions>();
        services.AddSingleton<JobBoard>();
        services.AddSingleton<ItemsBeingWritten>();
        services.AddSingleton<LibraryClashes>();
        services.AddSingleton<LibraryCopies>();
        services.AddSingleton<PartialItems>();
        services.AddSingleton<IndexPathLength>();
        services.AddSingleton<JobMoves>();
        services.AddSingleton<JobCopies>();
        services.AddSingleton<FileTransfers>();
        services.AddSingleton<ExtractedPlacing>();
        services.AddSingleton<JobExtractions>();
        services.AddSingleton<ZipPlacing>();
        services.AddSingleton<JobCompressions>();
        services.AddSingleton<JobEndings>();
        services.AddSingleton<FileJobs>();
        services.AddSingleton<Transfers.LibrarySide.LibraryTransferIndex>();
        services.AddSingleton<Transfers.LibrarySide.LibraryTransfers>();
        services.AddSingleton<Transfers.LibrarySide.LibraryTransferTags>();
        services.AddSingleton<Transfers.TransferTagSides>();
        services.AddSingleton<Transfers.Jobs.TransferJobs>();
        services.AddSingleton<Sync.RunFiles.SyncRecords>();
        services.AddSingleton<Sync.RunFiles.SyncFiles>();
        services.AddSingleton<Sync.Jobs.SyncJobStore>();
        services.AddSingleton<Sync.Runs.SyncRunner>();
        AddConnectionIndex(services);
        services.AddSingleton<UploadRecords>();
        services.AddSingleton<UploadPlaces>();
        services.AddSingleton<Uploads>();
        services.AddSingleton<UploadChunks>();
        services.AddSingleton<UploadArrivals>();
        services.AddSingleton<UploadFinisher>();
        services.AddSingleton<Archives>();
        // Shared by every library (the application's instance, handed to each one), like FfmpegLimits.
        services.TryAddSingleton<Files.Compression.Catalogs.ArchiveBuildGate>();
        services.AddSingleton<Files.Compression.Catalogs.ArchiveCatalogs>();
        services.AddSingleton<Properties>();
        services.AddSingleton<PhotoPropertyReads>();
        services.AddSingleton<PropertyJobs>();
        services.AddSingleton<NewNameChecks>();
        services.AddSingleton<FileOperations>();
        services.AddSingleton<FileRenames>();
        services.AddSingleton<FileDeletes>();
        AddContentWrites(services);
    }

    /// <summary>The trash: what goes in, where it is kept, how it is listed, restored and purged.</summary>
    private static void AddTrash(IServiceCollection services)
    {
        services.AddSingleton<TrashChanges>();
        services.AddSingleton<DeletedPreviews>();
        services.AddSingleton<TrashStorage>();
        services.AddSingleton<TrashIndex>();
        services.AddSingleton<TrashFolderSettings>();
        services.AddSingleton<TrashPurge>();
        services.AddSingleton<Trash>();
        services.AddSingleton<TrashListing>();
        services.AddSingleton<TrashRestorer>();
    }

    /// <summary>
    /// Saves over a file keeping its row (the editors', the network drive's), and files written from a stream.
    /// </summary>
    private static void AddContentWrites(IServiceCollection services)
    {
        services.AddSingleton<Files.Writing.ContentSwaps>();
        services.AddSingleton<FileContent>();
        services.AddSingleton<Files.StreamedWrites.StreamedFiles>();
        services.AddSingleton<Files.Quotas.SpaceQuotas>();
        services.AddSingleton<Files.StreamedWrites.StreamedPlacing>();
        services.AddSingleton<Files.StreamedWrites.RenameSaves>();
    }

    /// <summary>The background tasks, what they run (duplicates, similar videos, relinking), their schedules.</summary>
    private static void AddTasks(IServiceCollection services)
    {
        services.AddSingleton<DuplicateFinder>();
        services.AddSingleton<DuplicateRemover>();
        services.AddSingleton<SimilarComparisonServices>();
        services.AddSingleton<SimilarVideoFinder>();
        services.AddSingleton<SimilarPictureFinder>();
        services.AddSingleton<RelinkPreviews>();
        services.AddSingleton<RelinkService>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<TaskEndings>();
        // Per space: the feeds of its pages tell owners of files sent through their drop links.
        services.AddSingleton<Access.Sharing.DropArrivals>();
        services.AddSingleton<TaskHistory>();
        services.AddSingleton<MediaTasks>();
        services.AddSingleton<BackgroundTasks>();
        services.AddSingleton<TaskScheduleService>();
    }

    /// <summary>
    /// The library's index of connections' files (agents/docs/features/connection-index.md); the server's
    /// part (<see cref="Connections.Indexing.ConnectionIndexSources"/>) is handed to each library by its host.
    /// </summary>
    private static void AddConnectionIndex(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<Connections.Indexing.ConnectionIndexLocks>();
        services.AddSingleton<Connections.Indexing.RemoteIndexTransactions>();
        services.AddSingleton<Connections.Indexing.RemoteIndexCleanup>();
        services.AddSingleton<Connections.Indexing.ConnectionIndexer>();
        services.AddSingleton<Connections.Indexing.ConnectionIndexes>();
        services.AddSingleton<Connections.Indexing.Following.ConnectionWatchers>();
        services.AddSingleton<Connections.Indexing.ConnectionIndexUpdates>();
        services.AddSingleton<Connections.Indexing.IndexListings.IndexListingPlaces>();
        services.AddSingleton<Connections.Indexing.IndexListings.RemoteIndexListings>();
        services.AddSingleton<Connections.Indexing.IndexSearch.RemoteIndexSearch>();
        services.AddSingleton<Connections.Indexing.IndexTags.RemoteFileTags>();
        services.AddSingleton<Connections.Indexing.IndexTags.RemoteScopeTagger>();
        // Previews of connections' files; their cache is the server's (AddConnectionCache), handed to each library.
        services.AddSingleton<Connections.Indexing.RemoteMediaRows>();
        services.AddSingleton<Connections.Previews.ConnectionPreviews>();
    }

    /// <summary>
    /// The log levels set for the categories named <c>Sfe…</c> before the namespaces became <c>Otools.Net.Sfe.*</c>
    /// still apply (<see cref="LegacyLogCategories"/>): in the server's container and in each library's.
    /// </summary>
    internal static void AddLegacyLogCategories(IServiceCollection services) =>
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IPostConfigureOptions<LoggerFilterOptions>, LegacyLogCategories>()
        );

    internal static void AddSettingsStore(IServiceCollection services, SfeOptions configured, string basePath)
    {
        var settingsFile = Path.GetFullPath(LibraryPaths.ExpandHome(configured.SettingsFile), basePath);
        services.TryAddSingleton(sp => new SettingsStore(
            settingsFile,
            sp.GetRequiredService<ILogger<SettingsStore>>()
        ));
    }
}
