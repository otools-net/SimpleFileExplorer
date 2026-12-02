import { TagSettingsRoutes } from './api-tags-settings';
import {
    ExposureReport,
    GettingStartedView,
    KeepAliveView,
    MailStatus,
    MailTestResult,
    StreamingStatus,
    SystemInfo,
} from '../admin/admin.models';
import { DuplicateResults, MissingFileResults, SimilarVideoResults } from '../tracking/tracking.models';
import { TrickplayActivity, TrickplayStatus } from '../trickplay/trickplay.models';
import { StreamProbe } from './config.models';
import { placeRoute } from './connection-place';
import { RelinkPassResult, RemovedDuplicate, TrickplayManifest, TrickplayStates } from './task.models';
import { encodePath } from './paths';

/**
 * The routes of the background work (a base of `Api`): trickplay, duplicates, similar videos, missing files,
 * streaming, the system's information, mail and keep alive.
 */
export abstract class MaintenanceRoutes extends TagSettingsRoutes {
    /** Trickplay of a video; rejects (404) when it has none yet. */
    trickplay = (path: string) => this.get<TrickplayManifest>(`trickplay/files/${encodePath(path)}`);
    /** Same, without queueing a video that has none (a thumbnail's hover preview). */
    existingTrickplay = (path: string) =>
        this.get<TrickplayManifest>(`trickplay/files/${encodePath(path)}`, { queue: 'false' });
    trickplayStatus = () => this.get<TrickplayStatus>('trickplay');
    /** Whether a picture has more than one frame (read from its structure on the server). */
    imageAnimation = (path: string) => this.get<{ animated: boolean }>(`files/animated/${encodePath(path)}`);
    /** Running videos, the first `limit` waiting ones and the last ones finished. */
    trickplayActivity = (limit: number) => this.get<TrickplayActivity>('trickplay/activity', { limit });
    /** Those of `paths` waiting or being processed. */
    trickplayStates = (paths: string[]) => this.post<TrickplayStates>('trickplay/states', { paths });
    /** Resolves with the status, also when trickplay is off (409). */
    checkTrickplay = () => this.post<TrickplayStatus>('trickplay');

    /** Groups of identical files under `path`, biggest first; `after`: the `next` value of the previous page. */
    duplicates = (query: { path: string; after: string | null }) => this.get<DuplicateResults>('duplicates', query);
    /** Deletes the copy at `path` after adding its tags to the identical copy `keep`. */
    removeDuplicate = (path: string, keep: string) => this.post<RemovedDuplicate>('duplicates/remove', { path, keep });
    /** Groups of similar videos of the last comparison, with its status. */
    similarVideos = (query: { path: string; after: string | null }) =>
        this.get<SimilarVideoResults>('similar-videos', query);
    /** Starts comparing the videos (nothing while a comparison runs). */
    compareVideos = () => this.post<SimilarVideoResults['status']>('similar-videos');
    /** Tagged files scans no longer find, with the files that may be them. */
    missingFiles = (query: { after: number | null }) => this.get<MissingFileResults>('missing-files', query);
    /** Relinks the missing files that have exactly one likely new place. */
    relinkMissingFiles = () => this.post<RelinkPassResult>('missing-files/relink');
    relinkMissingFile = (id: number, path: string) => this.post<void>(`missing-files/${id}/relink`, { path });
    /** Forgets one missing file, or all of them when `id` is omitted. */
    forgetMissingFiles = (id?: number) => this.delete<void>(id === undefined ? 'missing-files' : `missing-files/${id}`);

    /** Whether `path` (of a connection when given) plays converted by the server, and its length; 404 if not. */
    streamProbe = (path: string, connection?: number | null) =>
        this.get<StreamProbe>(`${placeRoute(connection)}streaming/probe`, { path });
    /** The videos the server converts now, in every library. */
    streamingStatus = () => this.get<StreamingStatus>('streaming/sessions');

    /** Where the library is on the server's disk, and the ffmpeg found. */
    systemInfo = () => this.get<SystemInfo>('system/info');
    exposure = () => this.get<ExposureReport>('system/exposure');
    mailStatus = () => this.get<MailStatus>('mail');
    setMailPassword = (password: string) => this.put<void>('mail/password', { password });
    removeMailPassword = () => this.delete<void>('mail/password');
    testMail = (to: string) => this.post<MailTestResult>('mail/test', { to });

    /** Whether the space's library folder is kept alive on its file server, and what the last pings found. */
    keepAlive = () => this.get<KeepAliveView>('keep-alive');
    /** The getting-started checklist: which first things to set up are done. */
    gettingStarted = () => this.get<GettingStartedView>('access/getting-started');
    /** Pings the space's folders now (also while keep alive is off). */
    pingKeepAlive = () => this.post<KeepAliveView>('keep-alive/ping');
}
