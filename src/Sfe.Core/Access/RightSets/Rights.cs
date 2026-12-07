namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// Every right of the server. Every function of the API and every setting is covered by one of them (the Api's
/// <c>RequireRight</c>, <see cref="Settings.SettingCatalog"/>); a test fails on a route that names none.
/// </summary>
public static class Rights
{
    /// <summary>List folders, search the index and see how a scan is going.</summary>
    public const string Browse = "library.browse";

    /// <summary>Open pictures, play videos and audio, and see thumbnails and previews along the timeline.</summary>
    public const string ViewFiles = "files.view";

    /// <summary>
    /// See what was added, moved, renamed, deleted and tagged in the folders one sees, and by whom
    /// (agents/docs/features/activity.md).
    /// </summary>
    public const string ViewActivity = "activity.view";

    /// <summary>
    /// Add, rename and remove the markers of videos that everyone who sees the video sees
    /// (agents/docs/features/video-markers.md); one's own markers need <see cref="Playback"/>.
    /// </summary>
    public const string ShareMarkers = "files.markers";

    /// <summary>Save files to your device.</summary>
    public const string Download = "files.download";

    /// <summary>Get a link that opens a file in an app such as VLC without signing in, for a limited time.</summary>
    public const string ExternalPlayer = "files.external";

    /// <summary>
    /// Give links to files and folders that people without an account can open, while the space allows public shares
    /// (agents/docs/features/public-shares.md).
    /// </summary>
    public const string Share = "files.share";

    /// <summary>See and end every public share of the space, and turn public shares on or off.</summary>
    public const string ManageShares = "shares.manage";

    /// <summary>
    /// Open the space as a network drive (WebDAV) with an access token, while the space allows it
    /// (agents/docs/features/webdav-server.md).
    /// </summary>
    public const string WebDav = "files.webdav";

    /// <summary>
    /// Make, change and remove the space's webhooks: addresses the server calls when things happen there
    /// (agents/docs/features/webhooks.md).
    /// </summary>
    public const string ManageWebhooks = "webhooks.manage";

    /// <summary>See and copy where files are on the server's disk.</summary>
    public const string CopyPaths = "files.copyPaths";

    /// <summary>
    /// Edit pictures and save the result as a new file, or over the original where you may also replace files.
    /// </summary>
    public const string EditImages = "files.edit";

    /// <summary>
    /// Play videos the browser can't play as they are: the server converts them with ffmpeg while they play, which
    /// keeps its processor busy.
    /// </summary>
    public const string Stream = "files.stream";

    /// <summary>Create new folders in the library.</summary>
    public const string CreateFolders = "files.createFolders";

    /// <summary>Rename files and folders. A folder's tags, folder rules and quick links follow it.</summary>
    public const string RenameFiles = "files.rename";

    /// <summary>
    /// Move files and folders to the space's trash, and restore what you deleted or what is in folders you may change.
    /// </summary>
    public const string DeleteFiles = "files.delete";

    /// <summary>Delete files and folders for good, without the trash, and empty the trash.</summary>
    public const string DeletePermanently = "files.deletePermanently";

    /// <summary>
    /// Move files and folders to other folders. Their tags, folder rules and quick links follow them.
    /// </summary>
    public const string MoveFiles = "files.move";

    /// <summary>Copy files and folders into folders you may change. Only what you may see is copied.</summary>
    public const string CopyFiles = "files.copy";

    /// <summary>Upload files and folders from your device into folders you may change.</summary>
    public const string UploadFiles = "files.upload";

    /// <summary>Create new empty files in the library, and save copies of text files.</summary>
    public const string CreateFiles = "files.createFiles";

    /// <summary>
    /// Extract zip, 7z, rar and tar archives, whole or only some entries, into folders you may change.
    /// </summary>
    public const string ExtractFiles = "files.extract";

    /// <summary>
    /// Compress files and folders you may download into a zip, with a password if you want one, saved in a folder you
    /// may change.
    /// </summary>
    public const string CompressFiles = "files.compress";

    /// <summary>See the tags of files, the tag list and the tag sidebar.</summary>
    public const string ViewTags = "tags.view";

    /// <summary>Add tags to files and remove them, also on whole folders and searches.</summary>
    public const string AssignTags = "tags.assign";

    /// <summary>
    /// Give files a rating of one to five stars, one rating per file for the whole space
    /// (agents/docs/features/favourites-and-ratings.md).
    /// </summary>
    public const string RateFiles = "files.rate";

    /// <summary>
    /// Write the description of files, one per file for the whole space (agents/docs/features/descriptions.md).
    /// </summary>
    public const string DescribeFiles = "files.describe";

    /// <summary>
    /// Make collections (albums) of the space's files, change one's own and share them with the space
    /// (agents/docs/features/collections.md).
    /// </summary>
    public const string EditCollections = "collections.edit";

    /// <summary>Create, rename, colour and delete tags, and clear the tag history.</summary>
    public const string ManageTags = "tags.manage";

    /// <summary>
    /// Give folders tags that every file put into them or their sub-folders gets, whether it is scanned, created,
    /// uploaded, copied or moved there.
    /// </summary>
    public const string FolderDefaultTags = "tags.folderDefaults";

    /// <summary>Start and stop scans of the space's library.</summary>
    public const string Scan = "index.scan";

    /// <summary>Forget a folder's files and tags, and keep scans out of it.</summary>
    public const string RemoveFromIndex = "index.remove";

    /// <summary>
    /// Keep folders out of scans, trickplay or thumbnails for the whole space. What is already indexed or made stays.
    /// </summary>
    public const string ExcludeFolders = "index.exclude";

    /// <summary>List files with the same content.</summary>
    public const string Duplicates = "tracking.duplicates";

    /// <summary>
    /// Remove a copy of a duplicate file, to the trash unless set otherwise. Its tags go to the copy kept.
    /// </summary>
    public const string RemoveDuplicates = "tracking.duplicatesRemove";

    /// <summary>Compare videos and list those that look alike.</summary>
    public const string SimilarVideos = "tracking.similar";

    /// <summary>
    /// List the files with tags, a rating or favourites that are no longer found, and relink or forget them.
    /// </summary>
    public const string MissingFiles = "tracking.missing";

    /// <summary>See the trickplay activity and start making trickplay.</summary>
    public const string ManageTrickplay = "trickplay.manage";

    /// <summary>See what is running, when tasks run next, and their history and logs.</summary>
    public const string ViewTasks = "tasks.view";

    /// <summary>Start and cancel background tasks.</summary>
    public const string RunTasks = "tasks.run";

    /// <summary>Create, change and delete schedules, and clear the task history.</summary>
    public const string ScheduleTasks = "tasks.schedule";

    /// <summary>Saved sync jobs (agents/docs/features/sync-jobs.md).</summary>
    public const string ManageSync = "sync.manage";

    /// <summary>
    /// Read and search the warnings, errors and messages the server logged for the space (server administrators see
    /// those of the whole server).
    /// </summary>
    public const string ViewLogs = "logs.view";

    /// <summary>Change the space's appearance, browsing and search settings.</summary>
    public const string InterfaceSettings = "settings.interface";

    /// <summary>Change how the space's video player and external player work.</summary>
    public const string PlaybackSettings = "settings.playback";

    /// <summary>Change what scans leave out, the file types they know and what they read in files.</summary>
    public const string ScanningSettings = "settings.scanning";

    /// <summary>Change the tag sidebar and its history.</summary>
    public const string TagSettings = "settings.tags";

    /// <summary>Change how duplicates, moved files and similar videos are found.</summary>
    public const string TrackingSettings = "settings.tracking";

    /// <summary>Change how thumbnails of pictures and videos are made.</summary>
    public const string ThumbnailSettings = "settings.thumbnails";

    /// <summary>Change which videos get trickplay, and how it is made.</summary>
    public const string TrickplaySettings = "settings.trickplay";

    /// <summary>Change how long task logs are kept.</summary>
    public const string TaskSettings = "settings.tasks";

    /// <summary>
    /// Change how long logs are kept and whether they are also written to files, for the whole server.
    /// </summary>
    public const string LogSettings = "settings.logs";

    /// <summary>Change where edited pictures are saved, and their quality.</summary>
    public const string EditorSettings = "settings.editor";

    /// <summary>Change which names new files and folders may have, and where the work files go.</summary>
    public const string FileSettings = "settings.files";

    /// <summary>
    /// Choose if and how often the library's folder is kept alive on its file server, and see the last pings.
    /// </summary>
    public const string KeepAliveSettings = "settings.keepAlive";

    /// <summary>
    /// Create accounts in the space, put them in its groups, choose what each group may do and open the space to
    /// visitors.
    /// </summary>
    public const string ManageMembers = "tenant.members";

    /// <summary>Keep your own theme, page sizes and player settings on the server.</summary>
    public const string OwnPreferences = "account.preferences";

    /// <summary>Change the password of your local account.</summary>
    public const string OwnPassword = "account.password";

    /// <summary>End every other session of one's own account at once (audit B6).</summary>
    public const string OwnSessions = "account.sessions";

    /// <summary>Keep folders and files at hand in the sidebar's quick links.</summary>
    public const string QuickLinks = "account.quickLinks";

    /// <summary>Go to one's home folder from the sidebar, and choose it.</summary>
    public const string HomeFolder = "account.homeFolder";

    /// <summary>Keep a folder listed in an order of its own, whatever order the other folders are listed in.</summary>
    public const string FolderOrder = "account.folderOrder";

    /// <summary>Keep the list of files one opened lately (the dashboard's Recent files).</summary>
    public const string RecentFiles = "account.recentFiles";

    /// <summary>Keep one's own favourite files (agents/docs/features/favourites-and-ratings.md).</summary>
    public const string Favourites = "account.favourites";

    /// <summary>
    /// Keep how far one played each video and audio file, to go on from there and see what one watched
    /// (agents/docs/features/watched-and-resume.md).
    /// </summary>
    public const string Playback = "account.playback";

    /// <summary>Make, see and revoke one's own personal access tokens.</summary>
    public const string OwnTokens = "account.tokens";

    /// <summary>See and revoke the access tokens of the accounts of the spaces one administers.</summary>
    public const string ManageTokens = "access.tokens";

    /// <summary>Open the API's documentation and try its routes.</summary>
    public const string ApiDocs = "system.apiDocs";

    /// <summary>Change the settings of the whole server and the defaults of every space.</summary>
    public const string ServerSettings = "server.settings";

    /// <summary>Create, change and delete spaces, and manage the accounts and groups of every space.</summary>
    public const string ManageTenants = "server.tenants";

    /// <summary>Create, change and delete any account, put it in any space and make server administrators.</summary>
    public const string ManageUsers = "server.users";

    /// <summary>
    /// Download a backup of the databases and configuration files. It holds password hashes and connection strings.
    /// </summary>
    public const string Backup = "server.backup";

    /// <summary>See the videos the server converts while they play, in every space, and who watches them.</summary>
    public const string ViewStreams = "server.streams";

    /// <summary>See and open the connections one is allowed to use (agents/docs/features/connections.md).</summary>
    public const string UseConnections = "connections.use";

    /// <summary>Connect storage of one's own, private to the account.</summary>
    public const string OwnConnections = "connections.own";

    /// <summary>Make and manage the connections of the space, and say which of its groups use the server's.</summary>
    public const string LibraryConnections = "connections.library";

    /// <summary>Make and manage the server's connections and offer them to spaces.</summary>
    public const string ServerConnections = "connections.server";
}
