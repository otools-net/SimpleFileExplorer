# Features: index of the notes

`agents/docs/features/`: one note per function of the app. One line per note: open a note only when the work touches
what it covers. A new note gets its line here ([AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

Access, accounts, server:

| Note | Covers | Code |
|---|---|---|
| [rights](rights.md) | adding a right, how rights are evaluated | `RightCatalog`, `RightsEvaluator`, `core/rights.ts` |
| [right-kinds](right-kinds.md) | Read/Write rights, read-only switches | `RightCatalog`, `access-parts.ts` |
| [item-access](item-access.md) | read-only or writable shown, and why | `ListingAccess`, `DiskWrites`, `library/read-only.ts` |
| [folder-access](folder-access.md) | per-folder permissions | `FolderPolicy`, `FolderRuleService`, `FolderChecks` |
| [accounts](accounts.md) | sign-in directories, space administrators | `Core/Access/`, `app/access/`, `app/account/` |
| [webhooks](webhooks.md) | signed messages to other programs when files are added, a scan or sync ends, a task fails | `Core/Webhooks/`, `Endpoints/Webhooks`, `app/webhooks` |
| [activity](activity.md) | the space's activity: grouped lines of what was added, moved, renamed, deleted and tagged, read through folder rules; the Activity page and the Recently added card | `Core/Activity/`, `Endpoints/Activity/`, `app/activity/` |
| [file-drop](file-drop.md) | links that receive files from guests (A2.1) | `SharedDrops`, `SharedEndpoints.Drop`, `share-drop.ts` |
| [single-sign-on](single-sign-on.md) | signing in with an OpenID Connect provider: settings, flow, accounts, groups | `OidcSignIns`, `SingleSignOnAccounts`, `SingleSignOnEndpoints` |
| [single-sign-on-security](single-sign-on-security.md) | single sign-on's threats and answers | `IdTokens`, `PendingSingleSignOns`, `FakeOidcProvider` |
| [quotas](quotas.md) | storage limits of the home folders: usage counted from the index, limits checked on every write | `StorageQuotas`, `SpaceQuotas`, `QuotaEndpoints` |
| [passkeys](passkeys.md) | passkeys: sign-in without a password, second step, My account; threats | `PasskeyEndpoints`, `WebAuthnChecks`, `account/passkeys/` |
| [proxy-sign-in](proxy-sign-in.md) | sign-in by a trusted reverse proxy's header (Authelia, Authentik forward auth) | `Security/ProxyHeaders/`, `SignInRules`, `ProxySignInSetupEndpoints` |
| [access-tokens](access-tokens.md) | personal access tokens (`Bearer`) | `AccessTokens`, `AccessTokenAuthentication`, `app/tokens/` |
| [public-shares](public-shares.md) | links for people without an account, off until an administrator turns them on | `PublicShareStore`, `PublicShareToken`, `FolderChecks` |
| [public-shares-security](public-shares-security.md) | public shares' threats and answers | `SecurityHeaders`, `RequestLimits`, `SignInThrottle` |
| [webdav-server](webdav-server.md) | the spaces as a network drive over WebDAV (reads, writes, locks) | `DavEndpoints`, `DavWrites`, `DavLocks` |
| [webdav-server-security](webdav-server-security.md) | the WebDAV server's threats and answers | `SignInThrottle`, `ServeFile`, `RequestLimits` |
| [mail](mail.md) | sending e-mail, password resets by e-mail | `Core/Mail/`, `MailResets`, `PasswordResetEndpoints` |
| [setup](setup.md) | setup code, first administrator | `SetupService`, `GeneratedSetupCode` |
| [local-start](local-start.md) | browser at start, command line, setup link, fast sign-in | `BrowserLauncher`, `CommandLine`, `LocalVisitor` |
| [installation-page](installation-page.md) | root, Urls, ffmpeg, https only from the web | `Maintenance/InstallationSettings` |
| [exposure-check](exposure-check.md) | how the server is exposed to the internet | `ExposureCheck`, `UnannouncedProxy`, `admin/exposure/` |
| [health-and-metrics](health-and-metrics.md) | `/health/live` and `/health/ready`, the `--health` probe and Docker `HEALTHCHECK`, the optional Prometheus `/metrics` page | `Monitoring/`, `ReadinessCheck`, `MetricsReport` |
| [branding](branding.md) | the server's name, logo, accent colour (shades per theme, before first paint) and sign-in picture | `AccentShades`, `BrandingEndpoints`, `core/branding/` |
| [server-modes](server-modes.md) | Local / External mode | `ServerModes`, `RequestGuard`, `core/server-modes.ts` |
| [update-migration](update-migration.md) | version check and update page after an upgrade | `MigrationCoordinator`, `app/migration/` |
| [backups](backups.md) | backup zip, download links | `BackupSources`, `Core/Backup/` |
| [settings-new-key](settings-new-key.md) | adding a setting | `SfeOptions`, `EditableSettings`, `settings-schema.ts` |
| [settings-levels](settings-levels.md) | environment/server/library/user layers, locks | `Core/Settings/`, `app/settings/` |
| [admin-page](admin-page.md) | administration sections, overview, sub-pages | `app/admin/` |
| [admin-search](admin-search.md) | search box of the administration page | `admin-search.ts` |
| [wizards](wizards.md) | the wizard framework, **adding a wizard** | `app/wizards/`, `testing/wizard-harness.ts` |
| [getting-started](getting-started.md) | the overview's getting-started checklist | `GettingStarted`, `admin/getting-started/` |
| [system-info](system-info.md) | System › About, Playback › Video streams | `api/system/info` |
| [pwa](pwa.md) | installed app: manifest, service worker (shell only), Android share target | `sw.ts`, `installed-app.ts`, `files/received/` |
| [qr-code](qr-code.md) | QR code to open SFE on a phone (overview card, ⋮ menu) | `LocalNetworkAddresses`, `shared/qr/` |
| [local-name](local-name.md) | `sfe.local` announced by mDNS, opt-in | `LocalNameAnnouncer`, `MdnsResponder`, `LocalNameGate` |
| [help](help.md) | help inside the app (`docs/` served) | `HelpDocs`, `HelpEndpoints`, `app/help/` |
| [client-library](client-library.md) | the C# package `Sfe.Client` | `src/Sfe.Client/`, `tests/Sfe.Client.Tests/` |

Connections, transfers, sync:

| Note | Covers | Code |
|---|---|---|
| [connections](connections.md) | external storage: model, levels, credentials, **open decisions** | `Core/Connections/`, `app/connections/` |
| [connection-files](connection-files.md) | browse, raw, zips, writes, uploads | `ConnectionFileEndpoints`, `ConnectionWriteEndpoints`, `RemoteListings` |
| [connection-providers](connection-providers.md) | adding a provider, the contract tests | `IConnectionProvider`, `IRemoteStorage`, `FakeProvider` |
| [connection-index](connection-index.md) | index of connection files: sync, search, tags | `Connections/Indexing/`, `ConnectionIndexEndpoints` |
| [connection-previews](connection-previews.md) | previews cache, media of connection files | `Connections/Previews/`, `ConnectionPreviewEndpoints` |
| [connection-trash](connection-trash.md) | deletes on connections, per provider | `ConnectionWriteEndpoints`, `ProviderCapabilities.OwnTrash` |
| [connection-folder-rules](connection-folder-rules.md) | folder rules inside connections | `ConnectionRuleService`, `ConnectionPolicies` |
| [dropbox](dropbox.md) | Dropbox | `Connections/Dropbox/`, `agents/tools/dropbox-check/` |
| [google-drive](google-drive.md) | Google Drive (reads so far) | `Connections/GoogleDrive/`, `agents/tools/google-drive-check/` |
| [webdav](webdav.md) | WebDAV | `Connections/WebDav/`, `SpooledUploads`, `agents/tools/webdav-check/` |
| [nextcloud](nextcloud.md) | Nextcloud (a kind on the WebDAV code) | `Connections/Nextcloud/`, `agents/tools/nextcloud-check/` |
| [sftp](sftp.md) | SFTP, the shared `FileServers/` layer | `Connections/Sftp/`, `Connections/FileServers/`, `agents/tools/sftp-check/` |
| [ftp](ftp.md) | FTP / FTPS | `Connections/Ftp/`, `agents/tools/ftp-check/` |
| [s3-connections](s3-connections.md) | S3-compatible storage (AWS, B2, Wasabi, MinIO, Garage): SigV4, prefixes, multipart | `Connections/S3/`, `S3Signer`, `agents/tools/s3-check/` |
| [transfers](transfers.md) | copy / move between the library and connections | `Core/Transfers/`, `TransferEndpoints` |
| [sync-research](sync-research.md) | other sync tools compared, design inputs | `Core/Transfers/` |
| [sync-jobs](sync-jobs.md) | saved sync jobs: runs, mirror, dry run, schedules | `Core/Sync/`, `SyncJobEndpoints`, `app/sync/` |

Listing and getting around:

| Note | Covers | Code |
|---|---|---|
| [listing-page](listing-page.md) | listing state, navigation, dialogs, infinite scroll | `app/library/`, `LibraryBrowser` |
| [position-restore](position-restore.md) | scroll restore, same-URL reloads | `items/listing-position.ts` |
| [folder-navigation](folder-navigation.md) | up / previous / next folder | `LibraryBrowser.Siblings` |
| [folder-tree](folder-tree.md) | the sidebar's folder tree, its phone sheet, drops on it | `LibraryBrowser.Folders`, `FolderTree`, `FolderTreeComponent` |
| [details-panel](details-panel.md) | the right-hand panel following the selection, `GET files/details` | `DetailsPanelComponent`, `FileDetailsEndpoints` |
| [folder-covers](folder-covers.md) | folder cards with pictures | `LibraryBrowser.Covers`, `CoversService` |
| [location-bar](location-bar.md) | compact sticky location bar | `app/library/location/` |
| [scroll-progress](scroll-progress.md) | position counter in the listing | `ScrollProgressComponent` |
| [scrollbar-gutter](scrollbar-gutter.md) | stable scrollbar gutter | `styles/base/page.css` |
| [quick-links](quick-links.md) | each user's quick links and saved searches | `QuickLinkService`, `app/library/quick-links/` |
| [dashboard](dashboard.md) | the dashboard page, widgets, start page setting | `app/dashboard/`, `StartPage` |
| [recent-files](recent-files.md) | each account's last files opened | `RecentFileService`, `RecentFileEndpoints` |
| [folder-order](folder-order.md) | an order kept per folder | `FolderOrderService`, `folder-order.service.ts` |
| [home-folder](home-folder.md) | each account's home folder per space | `HomeFolderService`, `app/library/home-folder/` |
| [selection-and-keys](selection-and-keys.md) | selection, the selection bar, arrow keys | `ListingStore`, `listing-keys.ts` |
| [top-bar](top-bar.md) | the top bar's View panel, search options, the quiet layout of the page | `ViewMenuComponent`, `search-options.ts`, `SortMenu` |
| [tile-size](tile-size.md) | the grid views' tile size slider, kept per browser | `TileSize`, `TileSizeComponent`, `timeline-layout.ts` |
| [grid-shapes](grid-shapes.md) | the grid's justified rows from the indexed shapes, or square tiles | `files/grid.css`, `PreviewsService.shapeOf`, `TileShape` |
| [rubber-band-selection](rubber-band-selection.md) | selecting with a rectangle drawn with the mouse, auto-scroll | `RubberBand`, `ListingSelection.paint`, `selection-gestures.ts` |
| [touch-selection](touch-selection.md) | a long press then a slide selects a run on phones | `TouchRun`, `ListingSelection.paint`, `holdAndSlide` |
| [folder-filter](folder-filter.md) | narrowing the folder listed to the names that contain a text, before paging | `NameFilter`, `FolderFilter`, `FolderFilterBoxComponent` |
| [command-palette](command-palette.md) | key registries, the `?` sheet, the Ctrl+K palette | `app/keys/`, `*-key-bindings.ts` |
| [overflow-menus](overflow-menus.md) | narrow screens: button rows with "⋯", phone layouts | `menus/overflow-row.ts`, `styles/overflow.css` |
| [context-menu](context-menu.md) | the app's right-click menu | `menus/context-menu.ts`, `ItemMenu`, `FolderMenu` |
| [theme](theme.md) | light/dark before first paint | `theme-boot.ts`, `ThemeService` |
| [notifications](notifications.md) | notification centre, toasts kept, task endings | `Notifications`, `ToastService`, `TaskEndings` |
| [change-feed](change-feed.md) | folder changes told to open listings (SSE) | `ChangeEndpoints`, `change-feed.service.ts` |
| [copy-paths](copy-paths.md) | copying full server paths | `CopyPathService` |

Index, search, tags:

| Note | Covers | Code |
|---|---|---|
| [indexing](indexing.md) | scans, removing folders from the index, scan as you go | `Core/Indexing/`, `ListingIndexer` |
| [folder-exclusions](folder-exclusions.md) | folders kept out of scans, trickplay, thumbnails | `FolderExclusions`, `ScanEndpoints` |
| [not-indexed-marks](not-indexed-marks.md) | fading files not in the index | `AttachIndexDataAsync`, `styles/items.css` |
| [resolution](resolution.md) | width/height, HR/LR marks, `w:`/`h:`/`r:` | `MediaDimensions`, `Core/Search/` |
| [duration](duration.md) | durations, badges, `d:` | `MediaDimensions`, `DirectoryIndexer` |
| [photo-details](photo-details.md) | EXIF/XMP/IPTC read at scan time, its columns, the Read photo details task | `PhotoDetailsReader`, `PhotoDetailsTask`, `PhotoDetailsModel` |
| [mini-player](mini-player.md) | the music player at the bottom of every page: its queue, Play folder, keys, kept per browser | `PlayQueue`, `MiniPlayerComponent`, `queue-tracks.ts` |
| [playlists](playlists.md) | M3U/M3U8 playlists read, shown, played and saved | `PlaylistEndpoints`, `PlaylistLocations`, `formats/playlist/` |
| [music-tags](music-tags.md) | tags of audio files read at scan time, their columns, the Read music tags task, `artist:`/`album:`/`genre:`/`year:`, Artist sort | `MusicTagsReader`, `MusicTagsTask`, `SearchMusicTerms` |
| [picture-stacks](picture-stacks.md) | a RAW file and its JPEG, Live Photos and bursts shown as one tile, acting on all their files | `stack-rules.ts`, `ListingStacks`, `StackPartsComponent` |
| [office-previews](office-previews.md) | thumbnails from the picture office documents hold, Word documents and spreadsheets in the viewer | `OfficeThumbnails`, `WordViewComponent`, `SpreadsheetViewComponent` |
| [model-viewer](model-viewer.md) | 3D models (glTF, GLB, STL, OBJ) turned and zoomed in the viewer | `ModelViewComponent`, `model-resources.ts`, `model-scene.ts` |
| [comic-reader](comic-reader.md) | comic books (CBZ/CB7/CBR/CBT) and folders of pictures read page by page, their covers and reading progress | `ComicCovers`, `ExploreEndpoints.Comics`, `formats/comic/` |
| [design-files](design-files.md) | Photoshop, Illustrator, EPS and SVG files shown by the picture SFE takes out of them; SVG cleaned before drawing | `DesignPictures`, `SvgCleaner`, `DesignViewComponent` |
| [heic-and-raw](heic-and-raw.md) | HEIC through ffmpeg from extracted tiles, RAW through the camera's JPEG preview, the pictures route and cache | `PictureDecoding`, `ShownPictures`, `HeifReader` |
| [timeline](timeline.md) | the timeline view by date taken, its counts per month, On this day | `TimelineService`, `library/timeline/`, `ListingTimeline` |
| [search-terms](search-terms.md) | query language, negation rule, quirks | `Core/Search/` |
| [search-sort](search-sort.md) | sorts, keyset cursors, match count | `FileSearchService` |
| [search-explain](search-explain.md) | live wording of the query | `library/search-explain/` |
| [search-history](search-history.md) | last searches per browser | `search-history.service.ts` |
| [tags](tags.md) | tag model, tag dialogs, picker | `Core/Tagging/`, `app/tags/` |
| [favourites-and-ratings](favourites-and-ratings.md) | each account's favourites, one shared rating per file, `fav:` / `rating:`, Rating sort | `FavouriteService`, `RatingService`, `library/marks/` |
| [search-filters](search-filters.md) | search box suggestions, filter panel, facet counts | `SearchSuggestionService`, `SearchFacetService`, `library/search-filters/` |
| [descriptions](descriptions.md) | one Markdown description per file for the space, `desc:` search, in the details panel, properties and under the viewer | `FileNoteService`, `FileNoteEndpoints`, `library/notes/` |
| [collections](collections.md) | albums of files in an order of their own, shared with the space or private, and links to them (A3.3) | `CollectionStore`, `CollectionEndpoints`, `app/collections/` |
| [watched-and-resume](watched-and-resume.md) | what each account played or read: resume, watched/read state, the Continue card | `PlaybackService`, `ContinueList`, `MediaPlayback` |
| [scope-tagging](scope-tagging.md) | tagging a whole folder or search | `ScopeTagger`, `ScopeTagsDialog` |
| [default-tags](default-tags.md) | default tags of folders | `FolderDefaultTags`, `DirectoryIndexer.NewEntry` |
| [missing-files](missing-files.md) | missing tagged files, relink | `Core/FileTracking/` |
| [library-health](library-health.md) | `health:` terms, scan health flags, the Library health page | `SearchHealthTerms`, `FileHealthCheck`, `app/health/` |
| [duplicates](duplicates.md) | duplicate groups and removal | `DuplicateFinder`, `DuplicateRemover` |
| [similar-videos](similar-videos.md) | video fingerprints and matching | `VideoFingerprint`, `VideoMatcher` |
| [similar-pictures](similar-pictures.md) | pictures that look alike: dHash of thumbnails, multi-index matching, removal | `PictureHashBackfill`, `PictureMatcher`, `SimilarPictureFinder` |

Media, viewers, players:

| Note | Covers | Code |
|---|---|---|
| [thumbnails](thumbnails.md) | thumbnail cache, previews, caching headers | `Core/Thumbnails/`, `PreviewsService` |
| [trickplay](trickplay.md) | timeline sheets, passes | `Core/Trickplay/`, `TrickplayWorker` |
| [hover-preview](hover-preview.md) | trickplay on hover / hold | `TrickplayHoverService` |
| [animated-hover](animated-hover.md) | large animated images played on hover | `ImageAnimation`, `AnimatedHoverService` |
| [picture-zoom](picture-zoom.md) | pictures in the viewer: size, drag, pinch | `library/viewer/viewer.component.ts` |
| [slideshow](slideshow.md) | the viewer's slideshow: timer, shuffle, full screen, wake lock | `library/viewer/slideshow/` |
| [viewer-follow](viewer-follow.md) | the viewer after its file is renamed, deleted or moved | `ViewerFollow`, `ListingStore.lastEdit` |
| [picture-editor](picture-editor.md) | browser edits, server saves | `app/editor/`, `Core/Editing/`, `EditorEndpoints` |
| [video-player](video-player.md) | shared player, size, cinema mode | `app/player/` |
| [video-tracks](video-tracks.md) | a video's chapters, sound tracks and subtitles in the player | `VideoTracksParser`, `SubtitleExtractor`, `PlayerTracks` |
| [video-markers](video-markers.md) | markers in videos (own or shared) and the A-B loop | `VideoMarkerService`, `MarkerEndpoints`, `PlayerMarkers` |
| [audio-player](audio-player.md) | the audio player in the viewer and archives | `AudioPlayerComponent`, `audio-player-texts.ts` |
| [audio-thumbnails](audio-thumbnails.md) | an audio file's cover as its thumbnail, else its waveform | `AudioThumbnails`, `ThumbnailRenderer`, `PreviewsService` |
| [video-streams](video-streams.md) | ffmpeg conversion while playing | `Core/Streaming/` |
| [external-player](external-player.md) | external player links, file tokens | `FileLinks`, `PlayerOptions` |
| [data-server](data-server.md) | serving files from another server | `DataServerUrl` |
| [text-viewer](text-viewer.md) | format registry, text files in the viewer | `app/formats/`, `TextCodec`, `TextEndpoints` |
| [text-editor](text-editor.md) | editing and saving text files | `text-session.ts`, `FileContent.OverwriteAsync` |
| [reading-preferences](reading-preferences.md) | reading settings of text, the `view?path=` page | `app/formats/reading/`, `view-page.component.ts` |
| [markdown-viewer](markdown-viewer.md) | Markdown rendered safely | `app/formats/markdown/` |
| [json-viewer](json-viewer.md) | JSON as a tree | `app/formats/json/` |
| [csv-viewer](csv-viewer.md) | CSV / TSV as a table, virtual rows | `app/formats/csv/`, `formats/virtual-rows.ts` |
| [subtitles-viewer](subtitles-viewer.md) | SRT / VTT cues next to the video | `app/formats/subtitles/`, `Core/Files/TextFiles/Subtitles` |
| [pdf-viewer](pdf-viewer.md) | PDF with pdf.js bundled | `app/formats/pdf/`, `angular.json` |
| [epub-reader](epub-reader.md) | EPUB with epub.js | `app/formats/epub/`, `EpubEntries`, `EpubEndpoints` |
| [flash-viewer](flash-viewer.md) | Flash movies played by Ruffle | `app/formats/flash/`, `FlashLinks`, `FlashEndpoints` |
| [archive-viewer](archive-viewer.md) | exploring archives in the viewer | `ExploreEndpoints`, `ArchiveCatalogs`, `app/formats/archive/` |

File operations:

| Note | Covers | Code |
|---|---|---|
| [new-folder-and-rename](new-folder-and-rename.md) | new folder, rename, item menu, F2 / Shift+N | `FileOperations`, `FileEndpoints`, `app/files/name.dialog.ts` |
| [batch-rename](batch-rename.md) | several items renamed at once | `app/files/batch-rename.dialog.ts` |
| [trash](trash.md) | delete, trash, restore, purge task | `Trash`, `FileTree`, `app/files/deleting/delete.dialog.ts` |
| [previous-versions](previous-versions.md) | versions kept in the trash when saved over | `PreviousVersions`, `VersionEndpoints` |
| [undo](undo.md) | Ctrl+Z, the tab's history of actions | `UndoHistory`, `MadeUndo`, `app.ts` |
| [move-and-copy](move-and-copy.md) | move/copy jobs, name clashes, clipboard, drops | `FileJobs`, `FileJobAccess`, `app/files/transfers/file-transfers.ts` |
| [uploads](uploads.md) | resumable chunked uploads, folder uploads | `Uploads`, `UploadEndpoints`, `app/files/uploads/uploads.ts` |
| [archives](archives.md) | downloads as one streamed zip, one-time links | `Archives`, `ArchiveEndpoints`, `ArchiveLinks` |
| [compression](compression.md) | zips made in the library (`ZipWriter`) | `ZipWriter`, `JobCompressions`, `files/archives/compress.dialog.ts` |
| [archive-extraction](archive-extraction.md) | extracting archives | `ArchiveExtractor`, `JobExtractions`, `files/archives/extract.dialog.ts` |
| [archive-reading](archive-reading.md) | reading zip/7z/rar/tar without unpacking, catalogs | `Core/Files/Compression/` |
| [properties](properties.md) | properties sheet, folder totals, checksums | `Properties`, `PropertyJobs`, `PropertyEndpoints` |
| [storage-usage](storage-usage.md) | space used and free, the sidebar's bar | `DiskSpace`, `StorageEndpoints`, `StorageUsageCache` |
| [partial-files](partial-files.md) | items being written (`.sfe-partial`), their progress | `PartialItems`, `ItemsBeingWritten`, `files/partial-files.ts` |
| [file-names](file-names.md) | names refused, keep-both names, portable names | `Core/Files/FileChanges/FileNames` |
| [work-folder](work-folder.md) | `.sfe` at the root or the server's data folder | `WorkFolder`, `LibraryPaths.TryResolve` |
| [path-moves](path-moves.md) | what follows a rename (index, settings, caches…) | `PathMoves` |

Background work:

| Note | Covers | Code |
|---|---|---|
| [background-tasks](background-tasks.md) | jobs, run history, run logs | `Core/Tasks/`, `app/tasks/` |
| [schedules](schedules.md) | task schedules | `TaskScheduleService`, `ScheduleCalculator` |
| [logs](logs.md) | server log: capture, files, search, rights | `Core/Logs/`, `AuditLogWorker`, `app/logs/` |
| [keep-alive](keep-alive.md) | network library folders pinged | `Core/KeepAlive/`, `KeepAliveWorker` |
