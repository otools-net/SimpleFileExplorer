import { LibraryRoutes } from './api-library';
import { withLevel, withQuery } from './api-query';
import { HomeFolder, QuickLink, RecentFile, SearchLinkAdd, TagSidebar } from '../../library/library.models';
import { SettingChanges } from '../../settings/settings.models';
import {
    FileTagChange,
    FolderDefaultTagsResult,
    ScopeTagChangeResult,
    ScopeTags,
    TagInput,
} from '../../tags/tag.models';
import { tagsRoute } from '../connection-place';
import { SettingLevel, SettingsValues, SettingsView } from '../models/setting.models';
import { FolderOrder } from '../models/models';
import {
    ContinueListing,
    FavouriteState,
    FavouritesChange,
    PlaybackReport,
    PlaybackState,
    RatingsChange,
    RatingState,
    WatchedChange,
} from '../../library/marks/file-mark.models';
import {
    FileTagChangeResult,
    FileTags,
    FolderDefaults,
    FolderDefaultTagsChange,
    ScopeTagChange,
    TagDetails,
    TagScope,
    TagSearchResults,
} from '../models/tag.models';

/**
 * The routes of tags, settings and the account's own lists (a base of `Api`): tags of files and folders, settings
 * and preferences, quick links, the home folder and recent files.
 */
export abstract class TagSettingsRoutes extends LibraryRoutes {
    readonly tags = (query: { q: string; limit: number }) => this.get<TagSearchResults>('tags', query);
    readonly tag = (id: number) => this.get<TagDetails>(`tags/${id}`);
    readonly createTag = (tag: TagInput) => this.post<TagDetails>('tags', tag);
    readonly updateTag = (id: number, tag: TagInput) => this.put<TagDetails>(`tags/${id}`, tag);
    readonly deleteTag = (id: number) => this.delete<void>(`tags/${id}`);
    readonly fileTags = (path: string, connection?: number | null) =>
        this.get<FileTags>(tagsRoute(connection), { path });
    readonly changeFileTags = (change: FileTagChange, c?: number | null) =>
        this.post<FileTagChangeResult>(tagsRoute(c), change);
    /** The tags of the files of a folder or of a search's matches (in the connection `c`), counted. */
    readonly scopeTags = (scope: TagScope, signal?: AbortSignal, c?: number | null) =>
        this.get<ScopeTags>(
            `${tagsRoute(c)}/scope`,
            { path: scope.path, recursive: scope.recursive, q: scope.query },
            signal,
        );
    /** Tags every file of a folder or every match of a search. Resolves with the problem (409) while a scan runs. */
    readonly changeScopeTags = (change: ScopeTagChange, c?: number | null) =>
        this.post<ScopeTagChangeResult | { detail?: string }>(`${tagsRoute(c)}/scope`, change);
    readonly fileViewed = (path: string) => this.post<void>('file-tags/viewed', { path });
    /** The default tags of a folder, its own and its parents'. */
    readonly folderDefaultTags = (path: string, signal?: AbortSignal) =>
        this.get<FolderDefaults>('folder-default-tags', { path }, signal);
    /** Changes a folder's default tags (and its files' when asked); a scan running: its problem (409). */
    readonly changeFolderDefaultTags = (change: FolderDefaultTagsChange) =>
        this.put<FolderDefaultTagsResult | { detail?: string }>('folder-default-tags', change);
    readonly tagSidebar = () => this.get<TagSidebar>('tags/sidebar');
    readonly clearTagHistory = () => this.delete<void>('tags/history');

    /** The settings of a level: the server's (server administrators) or the space's; else the caller's default. */
    readonly settings = (level?: SettingLevel) => this.get<SettingsView>('settings', { level });
    readonly saveSettings = (values: SettingsValues, level?: SettingLevel) =>
        this.put<SettingsView>(withLevel('settings', level), values);
    /** Saves only the settings (and locks) in `changes` at `level`: what the level has for the others stays. */
    readonly saveSettingChanges = (changes: SettingChanges, level?: SettingLevel) =>
        this.patch<SettingsView>(withLevel('settings', level), changes);
    /** Locks `keys` at `level` for the levels below; the other settings it may lock are unlocked. */
    readonly saveSettingLocks = (keys: string[], level: SettingLevel) =>
        this.put<SettingsView>(withLevel('settings/locks', level), { keys });
    readonly resetSettings = (level?: SettingLevel) => this.delete<SettingsView>(withLevel('settings', level));
    /** The signed-in user's own preferences (the user level). */
    readonly preferences = () => this.get<SettingsView>('me/preferences');
    readonly savePreferences = (values: SettingsValues) => this.put<SettingsView>('me/preferences', values);
    /** Saves only the preferences in `changes.values`; the others keep following the space. */
    readonly savePreferenceChanges = (changes: SettingChanges) => this.patch<SettingsView>('me/preferences', changes);
    readonly resetPreferences = () => this.delete<SettingsView>('me/preferences');
    /** The signed-in user's quick links in the library, in order. */
    readonly quickLinks = () => this.get<QuickLink[]>('me/quick-links');
    /** Adds `paths` before the link at `position` (else at the end), moving those there; answers the whole list. */
    readonly addQuickLinks = (paths: string[], position: number | null = null) =>
        this.post<QuickLink[]>('me/quick-links', { paths, position });
    readonly removeQuickLink = (path: string) => this.delete<QuickLink[]>(withQuery('me/quick-links', { path }));
    /** Moves the links `ids` (any kind) before the link at `position`; answers the whole list. */
    readonly moveQuickLinks = (ids: number[], position: number) =>
        this.post<QuickLink[]>('me/quick-links', { ids, position });
    /** Removes the link `id` (a saved search, or any other); answers the whole list. */
    readonly removeQuickLinkId = (id: number) => this.delete<QuickLink[]>(withQuery('me/quick-links', { id }));
    /** Saves a search at the end of the quick links; answers the whole list. */
    readonly addSearchLink = (search: SearchLinkAdd) => this.post<QuickLink[]>('me/quick-links/search', search);
    readonly renameSearchLink = (id: number, name: string) => this.patch<QuickLink[]>(`me/quick-links/${id}`, { name });
    readonly homeFolder = () => this.get<HomeFolder>('me/home-folder');
    readonly setHomeFolder = (path: string) => this.put<HomeFolder>('me/home-folder', { path });
    readonly clearHomeFolder = () => this.delete<HomeFolder>('me/home-folder');
    /** Keeps `order` for the library folder `path` (folder-order.md). */
    readonly setFolderOrder = (path: string, sort: FolderOrder['field'], descending: boolean) =>
        this.put<{ path: string; order: FolderOrder | null }>('me/folder-order', { path, sort, descending });
    /** Forgets the library folder `path`'s own order: it is listed as the others again. */
    readonly clearFolderOrder = (path: string) =>
        this.delete<{ path: string; order: null }>(withQuery('me/folder-order', { path }));
    readonly recentFiles = () => this.get<RecentFile[]>('me/recent-files');
    readonly recordRecentFile = (path: string) => this.post<void>('me/recent-files', { path });
    readonly clearRecentFiles = () => this.delete<void>('me/recent-files');
    /** The account's favourites among the files of the library (favourites-and-ratings.md). */
    readonly setFavourites = (change: FavouritesChange) => this.put<FavouriteState[]>('me/favourites/batch', change);
    /** The ratings of files of the library, the same for everyone in the space (favourites-and-ratings.md). */
    readonly rateFiles = (change: RatingsChange) => this.put<RatingState[]>('file-ratings/batch', change);
    /** Where the player is in a file of the library (watched-and-resume.md). */
    readonly reportPlayback = (report: PlaybackReport) => this.put<PlaybackState>('me/playback', report);
    /** The same, when the page or the file is left: sent even if the page goes away. */
    readonly reportPlaybackOnLeave = (report: PlaybackReport) => this.putOnLeave('me/playback', report);
    /** Marks files as watched for the account, or forgets how far it played them. */
    readonly setWatched = (change: WatchedChange) => this.put<PlaybackState[]>('me/playback/batch', change);
    /** The files the account started and didn't finish, the latest first (the dashboard's Continue). */
    readonly continueList = (limit: number) => this.get<ContinueListing>(withQuery('me/playback/continue', { limit }));
}
