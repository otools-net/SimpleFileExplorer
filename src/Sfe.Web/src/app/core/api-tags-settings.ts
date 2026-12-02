import { LibraryRoutes } from './api-library';
import { withLevel, withQuery } from './api-query';
import { HomeFolder, QuickLink, RecentFile, TagSidebar } from '../library/library.models';
import { SettingChanges } from '../settings/settings.models';
import { FileTagChange, FolderDefaultTagsResult, ScopeTagChangeResult, ScopeTags, TagInput } from '../tags/tag.models';
import { tagsRoute } from './connection-place';
import { SettingLevel, SettingsValues, SettingsView } from './setting.models';
import {
    FileTagChangeResult,
    FileTags,
    FolderDefaults,
    FolderDefaultTagsChange,
    ScopeTagChange,
    TagDetails,
    TagScope,
    TagSearchResults,
} from './tag.models';

/**
 * The routes of tags, settings and the account's own lists (a base of `Api`): tags of files and folders, settings
 * and preferences, quick links, the home folder and recent files.
 */
export abstract class TagSettingsRoutes extends LibraryRoutes {
    tags = (query: { q: string; limit: number }) => this.get<TagSearchResults>('tags', query);
    tag = (id: number) => this.get<TagDetails>(`tags/${id}`);
    createTag = (tag: TagInput) => this.post<TagDetails>('tags', tag);
    updateTag = (id: number, tag: TagInput) => this.put<TagDetails>(`tags/${id}`, tag);
    deleteTag = (id: number) => this.delete<void>(`tags/${id}`);
    fileTags = (path: string, connection?: number | null) => this.get<FileTags>(tagsRoute(connection), { path });
    changeFileTags = (change: FileTagChange, c?: number | null) => this.post<FileTagChangeResult>(tagsRoute(c), change);
    /** The tags of the files of a folder or of a search's matches (in the connection `c`), counted. */
    scopeTags = (scope: TagScope, signal?: AbortSignal, c?: number | null) =>
        this.get<ScopeTags>(
            `${tagsRoute(c)}/scope`,
            { path: scope.path, recursive: scope.recursive, q: scope.query },
            signal,
        );
    /** Tags every file of a folder or every match of a search. Resolves with the problem (409) while a scan runs. */
    changeScopeTags = (change: ScopeTagChange, c?: number | null) =>
        this.post<ScopeTagChangeResult | { detail?: string }>(`${tagsRoute(c)}/scope`, change);
    fileViewed = (path: string) => this.post<void>('file-tags/viewed', { path });
    /** The default tags of a folder, its own and its parents'. */
    folderDefaultTags = (path: string, signal?: AbortSignal) =>
        this.get<FolderDefaults>('folder-default-tags', { path }, signal);
    /** Changes a folder's default tags (and its files' when asked); a scan running: its problem (409). */
    changeFolderDefaultTags = (change: FolderDefaultTagsChange) =>
        this.put<FolderDefaultTagsResult | { detail?: string }>('folder-default-tags', change);
    tagSidebar = () => this.get<TagSidebar>('tags/sidebar');
    clearTagHistory = () => this.delete<void>('tags/history');

    /** The settings of a level: the server's (server administrators) or the space's; else the caller's default. */
    settings = (level?: SettingLevel) => this.get<SettingsView>('settings', { level });
    saveSettings = (values: SettingsValues, level?: SettingLevel) =>
        this.put<SettingsView>(withLevel('settings', level), values);
    /** Saves only the settings (and locks) in `changes` at `level`: what the level has for the others stays. */
    saveSettingChanges = (changes: SettingChanges, level?: SettingLevel) =>
        this.patch<SettingsView>(withLevel('settings', level), changes);
    /** Locks `keys` at `level` for the levels below; the other settings it may lock are unlocked. */
    saveSettingLocks = (keys: string[], level: SettingLevel) =>
        this.put<SettingsView>(withLevel('settings/locks', level), { keys });
    resetSettings = (level?: SettingLevel) => this.delete<SettingsView>(withLevel('settings', level));
    /** The signed-in user's own preferences (the user level). */
    preferences = () => this.get<SettingsView>('me/preferences');
    savePreferences = (values: SettingsValues) => this.put<SettingsView>('me/preferences', values);
    /** Saves only the preferences in `changes.values`; the others keep following the space. */
    savePreferenceChanges = (changes: SettingChanges) => this.patch<SettingsView>('me/preferences', changes);
    resetPreferences = () => this.delete<SettingsView>('me/preferences');
    /** The signed-in user's quick links in the library, in order. */
    quickLinks = () => this.get<QuickLink[]>('me/quick-links');
    /** Adds `paths` before the link at `position` (else at the end), moving those there; answers the whole list. */
    addQuickLinks = (paths: string[], position: number | null = null) =>
        this.post<QuickLink[]>('me/quick-links', { paths, position });
    removeQuickLink = (path: string) => this.delete<QuickLink[]>(withQuery('me/quick-links', { path }));
    homeFolder = () => this.get<HomeFolder>('me/home-folder');
    setHomeFolder = (path: string) => this.put<HomeFolder>('me/home-folder', { path });
    clearHomeFolder = () => this.delete<HomeFolder>('me/home-folder');
    recentFiles = () => this.get<RecentFile[]>('me/recent-files');
    recordRecentFile = (path: string) => this.post<void>('me/recent-files', { path });
    clearRecentFiles = () => this.delete<void>('me/recent-files');
}
