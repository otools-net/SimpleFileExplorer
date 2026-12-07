import { FileRoutes } from './api-files';
import { API_BASE } from './api-requests';
import { params, withQuery } from './api-query';
import { EditedImageAccess } from '../../editor/editor.models';
import { ChecksumAlgorithm, FolderTotals, PhotoProperties, PropertyJob } from '../../files/file.models';
import { ArchiveAnswer, TextFile, TextPart, TextToSave } from '../../formats/format.models';
import { ArchiveSearchAnswer, ArchiveUnlockAnswer } from '../models/archive.models';
import { TextVersion, SubtitleVideo, SaveTextResult, EditedImage, SaveImageResult } from '../models/config.models';
import { FileDetails, FileNote, ItemProperties, FileOperationResult } from '../models/models';
import { placeRoute } from '../connection-place';
import type { PlaylistView } from '../../formats/playlist/playlist.models';
import type { ComicPagesAnswer } from '../../formats/comic/comic.models';

/**
 * The routes of what files hold (a base of `Api`): properties, archives explored, texts read and saved, pictures
 * edited.
 */
export abstract class FileContentRoutes extends FileRoutes {
    readonly properties = (path: string) => this.get<ItemProperties>('files/properties', { path });
    /** What the details panel shows of an item: its properties, versions, links and indexed photo details. */
    readonly fileDetails = (path: string, signal?: AbortSignal) =>
        this.get<FileDetails>('files/details', { path }, signal);
    /** What the index knows below a folder. */
    readonly folderTotals = (path: string, signal?: AbortSignal) =>
        this.get<FolderTotals>('files/properties/totals', { path }, signal);
    /** The details that a picture or video holds, read from the file now. */
    readonly photoProperties = (path: string, signal?: AbortSignal) =>
        this.get<PhotoProperties>('files/properties/photo', { path }, signal);
    /** A file's description (`text` null when it has none). */
    readonly fileNote = (path: string, signal?: AbortSignal) => this.get<FileNote>('file-notes', { path }, signal);
    /** Writes a file's description; a text of spaces only takes it away. */
    readonly setFileNote = (path: string, text: string) => this.put<FileNote>('file-notes', { path, text });
    readonly countFolder = (path: string) => this.post<PropertyJob>('files/properties/count', { path });
    readonly startChecksum = (path: string, algorithm: ChecksumAlgorithm) =>
        this.post<PropertyJob>('files/properties/checksum', { path, algorithm });
    /**
     * A folder of an archive (`folder`: its id; `at`: its path inside the archive; the root without them): a page, the
     * reading of its list so far (ask again), or 409 `not-explorable`.
     */
    readonly exploreArchive = (
        path: string,
        where: {
            folder?: number | null;
            at?: string | null;
            after?: string | null;
            limit?: number | null;
            unlock?: string | null;
        } = {},
        signal?: AbortSignal,
    ) =>
        this.send(
            this.http.get<ArchiveAnswer>(API_BASE + 'files/explore', {
                params: params({ path, folder: where.folder, at: where.at, after: where.after, limit: where.limit }),
                headers: where.unlock
                    ? this.headers(false).set('X-SFE-Archive-Unlock', where.unlock)
                    : this.headers(false),
            }),
            signal,
        );
    /**
     * Folders and files of an archive whose name holds `q` (2 characters or more), in pages that go on with `after`;
     * with `folder`, only those right inside that folder, in its order.
     */
    readonly searchArchive = (
        path: string,
        query: { q: string; folder?: number | null; after?: string | null; unlock?: string | null },
        signal?: AbortSignal,
    ) =>
        this.send(
            this.http.get<ArchiveSearchAnswer>(API_BASE + 'files/explore/search', {
                params: params({ path, q: query.q, folder: query.folder, after: query.after }),
                headers: query.unlock
                    ? this.headers(false).set('X-SFE-Archive-Unlock', query.unlock)
                    : this.headers(false),
            }),
            signal,
        );
    /**
     * A text file inside an archive (its listing's id, or its path in the archive), decoded as `textFile` decodes a
     * library file; read only.
     */
    readonly archiveText = (
        path: string,
        entry: number | string,
        query: { encoding?: string | null; unlock?: string | null } = {},
        signal?: AbortSignal,
    ) =>
        this.send(
            this.http.get<TextFile>(API_BASE + 'files/explore/text', {
                params: params({
                    path,
                    ...(typeof entry === 'number' ? { id: entry } : { at: entry }),
                    encoding: query.encoding,
                }),
                headers: query.unlock
                    ? this.headers(false).set('X-SFE-Archive-Unlock', query.unlock)
                    : this.headers(false),
            }),
            signal,
        );
    /**
     * Tries `password` on an archive: an unlock for the requests about it (kept by the page only), the list still being
     * read, or 409 `not-protected`; a wrong password rejects (422 `wrong-password`), too many tries too (429).
     */
    readonly unlockArchive = (path: string, password: string) =>
        this.post<ArchiveUnlockAnswer>('files/explore/unlock', { path, password });
    /** The pages of a comic book (its pictures, in reading order), the reading of its list so far, or 409. */
    readonly comicPages = (path: string, signal?: AbortSignal) =>
        this.get<ComicPagesAnswer>('files/comic/pages', { path }, signal);
    /** A text file (413 `too-large`, 415 `not-text`), in `encoding` if given; a connection's (read only) if given. */
    readonly textFile = (path: string, signal?: AbortSignal, encoding?: string | null, connection?: number | null) =>
        this.get<TextFile>(`${placeRoute(connection)}files/text`, { path, encoding }, signal);
    /** About `length` bytes of a text file of any size from `offset` (-1: its end), cut at whole lines. */
    readonly textPart = (
        path: string,
        offset: number,
        length?: number | null,
        encoding?: string | null,
        signal?: AbortSignal,
    ) => this.get<TextPart>('files/text/part', { path, offset, length, encoding }, signal);
    /** Its version now (read again only when its size or time are not those of `known`); null over 10 MB. */
    readonly textVersion = (path: string, known: string | null) =>
        this.get<TextVersion>('files/text/version', { path, known });
    /** The entries of a playlist (`.m3u`, `.m3u8`), each with the file it points to when the session may open it. */
    readonly playlist = (path: string, signal?: AbortSignal) =>
        this.get<PlaylistView>('files/playlist', { path }, signal);
    /** The video next to a subtitle file, named as it is (`Film.en.srt` → `Film.mkv`). */
    readonly subtitleVideo = (path: string, signal?: AbortSignal) =>
        this.get<SubtitleVideo>('files/text/video', { path }, signal);
    /**
     * Saves text over the file `path`, if it is still `version` (`*`: whatever it is): 412 `file-changed` when it
     * changed meanwhile, 422 `not-encodable`; a 409 (link, read-only, scan) answers its problem.
     */
    readonly saveText = (path: string, text: TextToSave, session: string, version: string) =>
        this.send(
            this.http.put<SaveTextResult>(
                API_BASE + withQuery('files/text', { path }),
                { ...text, session },
                { headers: this.headers(true).set('If-Match', version === '*' ? '*' : `"${version}"`) },
            ),
        );
    /** Saves text as the new file `name` in the folder `path` (409 `file-exists` when the name is taken). */
    readonly saveTextCopy = (path: string, name: string, text: TextToSave) =>
        this.post<FileOperationResult>('files/text', { path, name, ...text });
    readonly propertyJob = (id: string) => this.get<PropertyJob>(`files/properties/jobs/${id}`);
    readonly cancelPropertyJob = (id: string) => this.delete<void>(`files/properties/jobs/${id}`);

    /**
     * Saves `image` (JPEG, PNG or WebP) as the edited version of the picture `path`: a new file, the original kept;
     * `place`: in the folder for edited pictures (the default), or beside the original.
     */
    readonly saveEditedImage = (path: string, image: Blob, place?: 'output' | 'beside') =>
        this.post<EditedImage>(withQuery('editor/images', { path, place }), image);
    /** The picture's version, and whether this account may save over it. */
    readonly editedImageAccess = (path: string) => this.get<EditedImageAccess>('editor/images/access', { path });
    /**
     * Saves `image` over the picture `path`, if it is still `version` (`*`: whatever it is): 412 `file-changed`
     * when it changed meanwhile; a 409 (link, read-only, scan) answers its problem.
     */
    readonly saveEditedImageOver = (path: string, image: Blob, session: string, version: string) =>
        this.send(
            this.http.put<SaveImageResult>(API_BASE + withQuery('editor/images', { path, session }), image, {
                headers: this.headers(true).set('If-Match', version === '*' ? '*' : `"${version}"`),
            }),
        );
}
