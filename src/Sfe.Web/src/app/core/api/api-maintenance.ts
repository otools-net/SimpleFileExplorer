import { TagSettingsRoutes } from './api-tags-settings';
import {
    ExposureReport,
    GettingStartedView,
    KeepAliveView,
    MailStatus,
    MailTestResult,
    ProxySignInStatus,
    SingleSignOnStatus,
    SingleSignOnTestResult,
    StreamingStatus,
    SystemInfo,
} from '../../admin/admin.models';
import type { NetworkAddresses } from '../../shared/qr/phone-addresses';
import { DuplicateResults, MissingFileResults, SimilarVideoResults } from '../../tracking/tracking.models';
import { TrickplayActivity, TrickplayStatus } from '../../trickplay/trickplay.models';
import { StreamProbe } from '../models/config.models';
import { placeRoute } from '../connection-place';
import { RelinkPassResult, RemovedDuplicate, TrickplayManifest, TrickplayStates } from '../models/task.models';
import { encodePath } from '../paths';
import type { VideoDetails, VideoMarker, VideoMarkerInput } from '../../player/tracks/video-tracks.models';

/**
 * The routes of the background work (a base of `Api`): trickplay, duplicates, similar videos, missing files,
 * streaming, the system's information, mail and keep alive.
 */
export abstract class MaintenanceRoutes extends TagSettingsRoutes {
    /** Trickplay of a video; rejects (404) when it has none yet. */
    readonly trickplay = (path: string) => this.get<TrickplayManifest>(`trickplay/files/${encodePath(path)}`);
    /** Same, without queueing a video that has none (a thumbnail's hover preview). */
    readonly existingTrickplay = (path: string) =>
        this.get<TrickplayManifest>(`trickplay/files/${encodePath(path)}`, { queue: 'false' });
    readonly trickplayStatus = () => this.get<TrickplayStatus>('trickplay');
    /** Whether a picture has more than one frame (read from its structure on the server). */
    readonly imageAnimation = (path: string) => this.get<{ animated: boolean }>(`files/animated/${encodePath(path)}`);
    /** Running videos, the first `limit` waiting ones and the last ones finished. */
    readonly trickplayActivity = (limit: number) => this.get<TrickplayActivity>('trickplay/activity', { limit });
    /** Those of `paths` waiting or being processed. */
    readonly trickplayStates = (paths: string[]) => this.post<TrickplayStates>('trickplay/states', { paths });
    /** Resolves with the status, also when trickplay is off (409). */
    readonly checkTrickplay = () => this.post<TrickplayStatus>('trickplay');

    /** Groups of identical files under `path`, biggest first; `after`: the `next` value of the previous page. */
    readonly duplicates = (query: { path: string; after: string | null }) =>
        this.get<DuplicateResults>('duplicates', query);
    /** Deletes the copy at `path` after adding its tags to the identical copy `keep`. */
    readonly removeDuplicate = (path: string, keep: string) =>
        this.post<RemovedDuplicate>('duplicates/remove', { path, keep });
    /** Groups of similar videos of the last comparison, with its status. */
    readonly similarVideos = (query: { path: string; after: string | null }) =>
        this.get<SimilarVideoResults>('similar-videos', query);
    /** Starts comparing the videos (nothing while a comparison runs). */
    readonly compareVideos = () => this.post<SimilarVideoResults['status']>('similar-videos');
    /** Files with tags, a rating or favourites that scans no longer find, with the files that may be them. */
    readonly missingFiles = (query: { after: number | null }) => this.get<MissingFileResults>('missing-files', query);
    /** Relinks the missing files that have exactly one likely new place. */
    readonly relinkMissingFiles = () => this.post<RelinkPassResult>('missing-files/relink');
    readonly relinkMissingFile = (id: number, path: string) => this.post<void>(`missing-files/${id}/relink`, { path });
    /** Forgets one missing file, or all of them when `id` is omitted. */
    readonly forgetMissingFiles = (id?: number) =>
        this.delete<void>(id === undefined ? 'missing-files' : `missing-files/${id}`);

    /** Whether `path` (of a connection when given) plays converted by the server, and its length; 404 if not. */
    readonly streamProbe = (path: string, connection?: number | null) =>
        this.get<StreamProbe>(`${placeRoute(connection)}streaming/probe`, { path });
    /** A video's chapters, sound and subtitle tracks, and the subtitle files beside it. */
    readonly videoTracks = (path: string, signal?: AbortSignal) =>
        this.get<VideoDetails>('videos/tracks', { path }, signal);
    /** The markers of a video that the account sees: the shared ones and its own. */
    readonly videoMarkers = (path: string, signal?: AbortSignal) =>
        this.get<VideoMarker[]>('videos/markers', { path }, signal);
    readonly addVideoMarker = (input: VideoMarkerInput) => this.post<VideoMarker>('videos/markers', input);
    readonly removeVideoMarker = (id: number) => this.delete<void>(`videos/markers/${id}`);
    /** The videos the server converts now, in every library. */
    readonly streamingStatus = () => this.get<StreamingStatus>('streaming/sessions');

    /** Where the library is on the server's disk, and the ffmpeg found. */
    readonly systemInfo = () => this.get<SystemInfo>('system/info');
    readonly exposure = () => this.get<ExposureReport>('system/exposure');
    readonly networkAddresses = () => this.get<NetworkAddresses>('system/addresses');
    readonly mailStatus = () => this.get<MailStatus>('mail');
    readonly setMailPassword = (password: string) => this.put<void>('mail/password', { password });
    readonly removeMailPassword = () => this.delete<void>('mail/password');
    readonly testMail = (to: string) => this.post<MailTestResult>('mail/test', { to });
    readonly singleSignOnStatus = () => this.get<SingleSignOnStatus>('sso');
    readonly setSingleSignOnSecret = (secret: string) => this.put<void>('sso/secret', { secret });
    readonly removeSingleSignOnSecret = () => this.delete<void>('sso/secret');
    readonly testSingleSignOn = () => this.post<SingleSignOnTestResult>('sso/test');
    readonly proxySignInStatus = () => this.get<ProxySignInStatus>('proxy-sign-in');

    /** Whether the space's library folder is kept alive on its file server, and what the last pings found. */
    readonly keepAlive = () => this.get<KeepAliveView>('keep-alive');
    /** The getting-started checklist: which first things to set up are done. */
    readonly gettingStarted = () => this.get<GettingStartedView>('access/getting-started');
    /** Pings the space's folders now (also while keep alive is off). */
    readonly pingKeepAlive = () => this.post<KeepAliveView>('keep-alive/ping');
}
