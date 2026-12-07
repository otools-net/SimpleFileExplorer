import { SessionRoutes } from './api-session';
import { API_BASE } from './api-requests';
import { chunkHeaders, params, QueryValue, UploadChunk } from './api-query';
import {
    AccessGain,
    ConflictChoice,
    CompressRequest,
    ExtractRequest,
    FileJobRequest,
    FileJobView,
    TransferRequest,
    UploadInfo,
    UploadStart,
    TrashPage,
    FileVersions,
    VersionRestore,
} from '../../files/file.models';
import { OwnQuota, TrashCount, StorageUsage } from '../../library/library.models';
import { ArchiveLink, DeleteResults, UploadCheck, FileOperationResult, FileLink } from '../models/models';
import { uploadsRoute } from '../connection-place';

/**
 * The routes of file operations (a base of `Api`): links, new folders and files, renames, deletes, the trash,
 * versions, file jobs, uploads and archives to download.
 */
export abstract class FileRoutes extends SessionRoutes {
    /** A link to `path` working without signing in, for a while: for external players. */
    readonly fileLink = (path: string) => this.post<FileLink>('files/links', { path });
    /** A link playing the Flash movie `path` in the player's frame, opening its folder's files to it, read only. */
    readonly flashLink = (path: string) => this.post<FileLink>('files/flash-links', { path });
    /** Creates the folder `name` in the folder `path`. Resolves with the conflict (409: name taken, scan running). */
    readonly createFolder = (path: string, name: string) =>
        this.post<FileOperationResult>('files/folders', { path, name });
    /** Creates the empty file `name` in the folder `path`. Resolves with the conflict (409) as `createFolder`. */
    readonly createFile = (path: string, name: string) =>
        this.post<FileOperationResult>('files/new-file', { path, name });
    /** Renames `path` to `name`, in its folder. Resolves with the conflict (409) as `createFolder`. */
    readonly renameItem = (path: string, name: string) =>
        this.post<FileOperationResult>('files/rename', { path, name });
    /** Deletes `paths`, to the trash or for good; a result per path. */
    readonly deleteItems = (paths: string[], permanent: boolean) =>
        this.post<DeleteResults>('files/delete', { paths, permanent });
    /** The trash, newest first (`before`: the `next` of the previous page); how many items of it the session sees. */
    readonly trash = (before: number | null = null) => this.get<TrashPage>('files/trash', { before });
    readonly trashCount = () => this.get<TrashCount>('files/trash/count');
    /** The folder this tab shows (null: none; a connection's: `connection`), followed for outside changes. */
    readonly watchFolder = (path: string | null, connection: number | null = null) =>
        this.put<{ watching: boolean }>('files/changes/watch', { path, connection });
    /** The space used and free on the disk holding a library folder (`path`), or in a connection's account (`id`). */
    /** The signed-in account's home folder and its storage limit in the space. */
    readonly ownQuota = () => this.get<OwnQuota>('me/quota');
    readonly storage = (id: number | null, path = '') =>
        id === null
            ? this.get<StorageUsage>('storage', path ? { path } : {})
            : this.getOrRefused<StorageUsage>(`connections/${id}/storage`, {});
    /** Puts an item of the trash back. Resolves with the conflict (409: a scan runs there...). */
    readonly restoreFromTrash = (id: number) => this.post<FileOperationResult>(`files/trash/${id}/restore`);
    readonly purgeFromTrash = (id: number) => this.delete<void>(`files/trash/${id}`);
    /** The previous versions of a file, kept in the trash when it was saved over. */
    readonly fileVersions = (path: string) => this.get<FileVersions>('files/versions', { path });
    /** Copies a version next to its file, or puts it in place of the file. Resolves with the conflict (409). */
    readonly restoreVersionCopy = (id: number) => this.post<FileOperationResult>(`files/versions/${id}/copy`);
    readonly restoreVersion = (id: number) => this.post<VersionRestore>(`files/versions/${id}/restore`);
    readonly emptyTrash = () => this.delete<{ purged: number }>('files/trash');
    /** Who would see or change more of the folders among `paths` once moved into `target`. */
    readonly checkMove = (paths: string[], target: string) =>
        this.post<{ gains: AccessGain[] }>('files/jobs/check', { paths, target });
    /** Starts a move or copy in the background; its first state. */
    readonly startFileJob = (request: FileJobRequest) => this.post<FileJobView>('files/jobs', request);
    /** Extracts an archive, compresses into a zip, moves or copies between places: jobs followed as moves are. */
    readonly startExtract = (request: ExtractRequest) => this.post<FileJobView>('files/jobs/extract', request);
    readonly startCompress = (request: CompressRequest) => this.post<FileJobView>('files/jobs/compress', request);
    readonly startTransfer = (request: TransferRequest) => this.post<FileJobView>('files/jobs/transfer', request);
    /** The session's moves and copies, running and recent, newest first. */
    readonly fileJobs = () => this.get<FileJobView[]>('files/jobs');
    readonly answerFileJob = (id: number, choice: ConflictChoice, forAll: boolean) =>
        this.post<void>(`files/jobs/${id}/answer`, { choice, forAll });
    readonly cancelFileJob = (id: number) => this.post<void>(`files/jobs/${id}/cancel`);
    readonly retryFileJob = (id: number) => this.post<FileJobView>(`files/jobs/${id}/retry`);
    /** Which of `names` (paths below `target` for a folder upload) are taken; `connection`: in its files. */
    readonly checkUploads = (target: string, names: string[], connection?: number | null) =>
        this.post<UploadCheck>(`${uploadsRoute(connection)}/check`, { target, names });
    readonly startUpload = (start: UploadStart, connection?: number | null) =>
        this.post<UploadInfo>(uploadsRoute(connection), start);
    /** The session's unfinished uploads into the library (not a connection's); `all`: everyone's (`settings.files`). */
    readonly uploads = (all = false, connection?: number | null) =>
        this.get<UploadInfo[]>(uploadsRoute(connection), { all: all || null });
    /** Sends `chunk` at offset `at`; the upload also on a 409 (the server has another offset): go on from there. */
    readonly sendUploadChunk = (
        id: string,
        at: number,
        chunk: UploadChunk,
        signal?: AbortSignal,
        connection?: number | null,
    ) =>
        this.send(
            this.http.put<UploadInfo>(API_BASE + `${uploadsRoute(connection)}/${id}`, chunk.bytes, {
                params: params({ offset: at }),
                headers: chunkHeaders(this.headers(true), chunk.digest),
            }),
            signal,
        );
    /** Puts a sent upload in its folder: the new file, the conflict (409: the name is taken), or null when skipped. */
    readonly finishUpload = (id: string, conflicts: ConflictChoice, connection?: number | null) =>
        this.post<FileOperationResult | null>(`${uploadsRoute(connection)}/${id}/finish`, { conflicts });
    readonly cancelUpload = (id: string, connection?: number | null) =>
        this.delete<void>(`${uploadsRoute(connection)}/${id}`);
    /** Changes a connection's files (`folders`, `rename`, `delete`, `transfer`: see `PlaceFiles`), or reads (`get`). */
    readonly connectionFiles = <T>(id: number, action: string, body: unknown) =>
        this.post<T>(`connections/${id}/files/${action}`, body);
    readonly connectionGet = <T>(id: number, action: string, query: Record<string, QueryValue>) =>
        this.getOrRefused<T>(`connections/${id}/files/${action}`, query);
    /** Names the items of a zip (of a connection's files with `connection`); the browser downloads it once. */
    readonly createArchive = (paths: string[], connection?: number) =>
        this.post<ArchiveLink>(connection ? `connections/${connection}/archive` : 'files/archive', { paths });
}
