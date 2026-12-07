import { ActivityList, ActivityQuery } from '../models/activity.models';
import { ApiRequests } from './api-requests';
import { API_BASE } from './api-requests';
import { params, withQuery } from './api-query';
import {
    ExcludedFolder,
    ExclusionKind,
    FolderCover,
    FolderSiblings,
    SubFolderPage,
    IndexedFolder,
    RemovedFromIndex,
    ScanStatus,
    SearchAsk,
    BrowseAsk,
    SearchResults,
    SortField,
    ConnectionSearchResults,
} from '../../library/library.models';
import type { OnThisDay, TimelineBuckets } from '../../library/timeline/timeline.models';
import type { SearchFacets, SearchSuggestion } from '../../library/search-filters/search-filters.models';
import { LogQuery, LogSearchResult } from '../../logs/log.models';
import { TaskOverview, TaskRunDetails, TaskSchedule, TaskScheduleInput } from '../../tasks/task.models';
import { ClientConfig } from '../models/config.models';
import { DirectoryListing, FolderExclusions } from '../models/models';
import { TaskActionResult, TaskInfo, TaskKind, TaskRunPage } from '../models/task.models';
import { helpFile } from '../../help/help-files';
import { HelpIndex } from '../../help/help.models';
import { SyncDryRunPage, SyncJobInput, SyncJobView } from '../models/sync.models';
import { WebhookCreated, WebhookDelivery, WebhookInput, WebhookList, WebhookView } from '../models/webhook.models';

/**
 * The routes of the library (the base of `Api`): the client's configuration, the help, browsing and searching, the
 * index, the tasks, the sync jobs and the logs.
 */
export abstract class LibraryRoutes extends ApiRequests {
    readonly config = () => this.get<ClientConfig>('config');
    /** The help (no redirect: its page tells a 401 itself); a page of it as Markdown: `helpPage`. */
    readonly helpIndex = () => this.get<HelpIndex>('help', {}, undefined, false);
    readonly helpPage = (path: string, signal?: AbortSignal) =>
        this.send(this.http.get(API_BASE + helpFile(path), { responseType: 'text' }), signal, false);

    readonly browse = (query: BrowseAsk, signal?: AbortSignal) => this.get<DirectoryListing>('browse', query, signal);
    /** The folders around `path` in its parent, in the given sort. */
    readonly siblings = (query: { path: string; sort: SortField; desc: boolean }, signal?: AbortSignal) =>
        this.get<FolderSiblings>('browse/siblings', query, signal);
    /** A page of the folders of `path` (the folder tree); `after`: the `next` of the page before. */
    readonly subFolders = (query: { path: string; after?: string; limit?: number }, signal?: AbortSignal) =>
        this.get<SubFolderPage>('browse/folders', query, signal);
    /** The first pictures of each folder of `paths` that exists (folder cards). */
    readonly folderCovers = (paths: string[], signal?: AbortSignal) =>
        this.post<FolderCover[]>('browse/covers', { paths }, signal);
    /** `after`: the `next` value of the previous page; a connection's files: `connectionSearch` (its index). */
    readonly search = (query: SearchAsk, signal?: AbortSignal) => this.get<SearchResults>('search', query, signal);
    /** Suggestions for the word `q` being typed in the search box, searching in `path`. */
    readonly searchSuggestions = (query: { q: string; path: string }, signal?: AbortSignal) =>
        this.get<SearchSuggestion[]>('search/suggest', query, signal);
    /** The files a search finds counted by kind, extension, year taken and tag (the filter panel's counts). */
    readonly searchFacets = (query: { q: string; path: string }, signal?: AbortSignal) =>
        this.get<SearchFacets>('search/facets', query, signal);
    /** How many pictures and videos of a folder (or a search there) were taken each month: the timeline's sizes. */
    readonly timeline = (query: { path: string; q: string }, signal?: AbortSignal) =>
        this.get<TimelineBuckets>('timeline', query, signal);
    /** The pictures and videos taken on the day of `date` (`yyyy-MM-dd`, today here) in earlier years. */
    readonly onThisDay = (date: string, signal?: AbortSignal) =>
        this.get<OnThisDay>('timeline/on-this-day', { date }, signal);
    readonly connectionSearch = (id: number, query: SearchAsk, signal?: AbortSignal) =>
        this.getOrRefused<ConnectionSearchResults>(`connections/${id}/search`, query, signal);

    readonly scanStatus = () => this.get<ScanStatus>('scan');
    readonly startScan = (path: string) => this.post<ScanStatus>('scan', { path });
    readonly cancelScan = () => this.delete<ScanStatus>('scan');
    /** What the index holds of a folder (counts), before removing it. */
    readonly indexedFolder = (path: string) => this.get<IndexedFolder>('index/folder', { path });
    /** Removes a folder from the index (not the disk); `exclude` keeps scans out too. A scan running: its status. */
    readonly removeFromIndex = (path: string, exclude: boolean) =>
        this.delete<RemovedFromIndex | ScanStatus>(`index/folder?${params({ path, exclude }).toString()}`);

    /** Every folder kept out of scans, trickplay or thumbnails in the space (those the session sees). */
    readonly folderExclusions = () => this.get<ExcludedFolder[]>('index/exclusions');
    /** Keeps a folder out of scans, trickplay or thumbnails (true) or lets it in again (false); absent kinds stay. */
    readonly setFolderExclusions = (path: string, changes: Partial<Record<ExclusionKind, boolean>>) =>
        this.put<FolderExclusions>('index/exclusions', { path, ...changes });

    /** The background tasks, their schedules and the server's clock. */
    readonly tasks = () => this.get<TaskOverview>('tasks');
    /** Resolves with the result also when the task could not start (409). */
    readonly startTask = (task: TaskKind, path: string | null = null) =>
        this.post<TaskActionResult>(`tasks/${task}/start?${params({ path }).toString()}`);
    /** Resolves with the task also when it wasn't running (409). */
    readonly cancelTask = (task: TaskKind) => this.post<TaskInfo>(`tasks/${task}/cancel`);
    readonly createSchedule = (schedule: TaskScheduleInput) => this.post<TaskSchedule>('tasks/schedules', schedule);
    readonly updateSchedule = (id: number, schedule: TaskScheduleInput) =>
        this.put<TaskSchedule>(`tasks/schedules/${id}`, schedule);
    readonly deleteSchedule = (id: number) => this.delete<void>(`tasks/schedules/${id}`);
    /** The next runs of a schedule being edited; rejects with its validation errors. */
    readonly previewSchedule = (schedule: TaskScheduleInput) =>
        this.post<{ runs: string[] }>('tasks/schedules/preview', schedule);
    /** Runs newest first; `before`: the `next` value of the previous page. */
    readonly taskRuns = (query: { task: TaskKind | null; before: number | null }) =>
        this.get<TaskRunPage>('tasks/runs', query);
    readonly taskRun = (id: number) => this.get<TaskRunDetails>(`tasks/runs/${id}`);
    readonly clearTaskRuns = () => this.delete<void>('tasks/runs');

    /** Saved sync jobs; a 409 (the job runs, a connection to sign in to again) rejects. */
    readonly syncJobs = () => this.get<SyncJobView[]>('sync-jobs');
    readonly syncJob = (id: number) => this.get<SyncJobView>(`sync-jobs/${id}`);
    readonly saveSyncJob = (id: number | null, job: SyncJobInput) =>
        this.changeOrRefused<SyncJobView>(
            id === null ? 'POST' : 'PUT',
            id === null ? 'sync-jobs' : `sync-jobs/${id}`,
            job,
        );
    readonly deleteSyncJob = (id: number) => this.changeOrRefused<void>('DELETE', `sync-jobs/${id}`);
    readonly runSyncJob = (id: number, how: { dryRun?: boolean; allowDeletes?: boolean } = {}) =>
        this.changeOrRefused<SyncJobView>('POST', withQuery(`sync-jobs/${id}/run`, how));
    readonly cancelSyncJob = (id: number) => this.changeOrRefused<void>('POST', `sync-jobs/${id}/cancel`);
    readonly syncDryRun = (id: number, after: number | null) =>
        this.get<SyncDryRunPage>(`sync-jobs/${id}/dry-run`, { after, limit: 200 });

    /** The space's webhooks (agents/docs/features/webhooks.md); a refused address rejects with the server's reason. */
    readonly webhooks = () => this.get<WebhookList>('webhooks');
    readonly createWebhook = (input: WebhookInput) => this.changeOrRefused<WebhookCreated>('POST', 'webhooks', input);
    readonly updateWebhook = (id: number, input: WebhookInput) =>
        this.changeOrRefused<WebhookView>('PUT', `webhooks/${id}`, input);
    readonly deleteWebhook = (id: number) => this.changeOrRefused<void>('DELETE', `webhooks/${id}`);
    readonly renewWebhookSecret = (id: number) =>
        this.changeOrRefused<{ secret: string }>('POST', `webhooks/${id}/secret`);
    readonly testWebhook = (id: number) => this.changeOrRefused<{ deliveryId: number }>('POST', `webhooks/${id}/test`);
    readonly webhookDeliveries = (id: number) => this.get<WebhookDelivery[]>(`webhooks/${id}/deliveries`);

    readonly logs = (query: LogQuery, signal?: AbortSignal) => this.get<LogSearchResult>('logs', { ...query }, signal);

    /** A page of the space's activity, as the reader may see it (agents/docs/features/activity.md). */
    readonly activity = (query: ActivityQuery, signal?: AbortSignal) =>
        this.get<ActivityList>('activity', { ...query }, signal);
}
