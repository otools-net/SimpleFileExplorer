import { HttpClient, HttpErrorResponse, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiError, toApiError } from '../core/api/api-error';
import { pathToken } from '../core/paths';
import { UploadChunk } from '../core/api/api-query';
import { SharedItemPage, SharedOpened, SharedSummary, SharedUpload } from './share.models';

/** The base of the guests' routes; relative, so the page also works under a virtual directory. */
export const SHARED_BASE = 'api/v1/shared/';

/**
 * The guests' routes of public shares (agents/docs/features/public-shares.md, §4), and nothing else: the share page
 * never uses the app's `Api`, so no route of the app is called and no refusal sends a guest to the sign-in page.
 * The token goes in the body of `open` only, never in an address; later requests carry the pass cookie that `open`
 * set (HttpOnly: never read here).
 */
@Injectable({ providedIn: 'root' })
export class SharedApi {
    private readonly http = inject(HttpClient);

    /** Opens the share of `token` (with its password, when it has one): the share, or that it needs a password. */
    open(token: string, password: string | null): Promise<SharedOpened> {
        // A change for the server's request guard: it needs `X-SFE-Request` (a page of another site can't add it).
        const headers = new HttpHeaders().set('X-SFE-Request', '1');
        return this.send(this.http.post<SharedOpened>(`${SHARED_BASE}open`, { token, password }, { headers }));
    }

    summary(id: number): Promise<SharedSummary> {
        return this.send(this.http.get<SharedSummary>(`${SHARED_BASE}${id}`));
    }

    /**
     * A page of the folder at `path` ('' = the shared folder, or the items of a share of items); a collection's page
     * comes after the cursor `after`.
     */
    items(id: number, path: string, from: number, after?: string): Promise<SharedItemPage> {
        let params = new HttpParams().set('path', path).set('from', String(from));
        if (after) params = params.set('after', after);
        return this.send(this.http.get<SharedItemPage>(`${SHARED_BASE}${id}/items`, { params }));
    }

    /** The file's bytes (a text view reads them whole). */
    bytes(url: string, signal?: AbortSignal): Promise<ArrayBuffer> {
        return this.send(this.http.get(url, { responseType: 'arraybuffer' }), signal);
    }

    /** The address of a file: shown (`download` false) or saved by the browser. */
    raw(id: number, path: string, download = false): string {
        const query = new URLSearchParams({ path });
        if (download) query.set('download', 'true');
        return `${SHARED_BASE}${id}/raw?${query}`;
    }

    /**
     * The folder of an EPUB book's files (`shared/{id}/epub/{book}/`): its path in base64url as one segment, so that
     * the links inside the book resolve under it; `-` for the book of a share of one file (its path is empty).
     */
    book(id: number, path: string): string {
        return `${SHARED_BASE}${id}/epub/${path ? pathToken(path) : '-'}/`;
    }

    thumbnail(id: number, path: string): string {
        return `${SHARED_BASE}${id}/thumbnail?${new URLSearchParams({ path })}`;
    }

    /** The whole share (`path` empty), or a folder of it, as one zip. */
    zip(id: number, path = ''): string {
        return path ? `${SHARED_BASE}${id}/zip?${new URLSearchParams({ path })}` : `${SHARED_BASE}${id}/zip`;
    }

    /** Starts sending a file through a drop link (one name, no folder). */
    startUpload(id: number, name: string, size: number, modified: number | null): Promise<SharedUpload> {
        const body = { name, size, modified: modified === null ? null : new Date(modified).toISOString() };
        return this.send(this.http.post<SharedUpload>(`${SHARED_BASE}${id}/uploads`, body, { headers: changing() }));
    }

    /**
     * Sends a chunk at `offset`; the upload as the server has it then. A 409 (the server has another offset, a reply
     * lost on the way) answers the upload too, so that the next chunk starts where the server is.
     */
    async sendChunk(
        id: number,
        upload: string,
        offset: number,
        chunk: UploadChunk,
        signal?: AbortSignal,
    ): Promise<SharedUpload> {
        const headers = changing().set('Content-Type', 'application/octet-stream').set('Content-Digest', chunk.digest);
        const url = `${SHARED_BASE}${id}/uploads/${upload}`;
        const request = this.http.put<SharedUpload>(url, chunk.bytes, { headers, params: { offset } });
        return this.send(request, signal, (error) =>
            error.status === 409 && isUpload(error.error) ? error.error : undefined,
        );
    }

    /** Puts a fully sent file into the link's folder. */
    finishUpload(id: number, upload: string): Promise<unknown> {
        const url = `${SHARED_BASE}${id}/uploads/${upload}/finish`;
        return this.send(this.http.post(url, null, { headers: changing() }));
    }

    /** Stops sending a file: what the server received is removed. */
    cancelUpload(id: number, upload: string): Promise<unknown> {
        return this.send(this.http.delete(`${SHARED_BASE}${id}/uploads/${upload}`, { headers: changing() }));
    }

    /** The answer as a promise; a refusal rejects as an `ApiError` (its status and problem type). Aborting cancels. */
    private send<T>(
        request: Observable<T>,
        signal?: AbortSignal,
        answered?: (error: HttpErrorResponse) => T | undefined,
    ): Promise<T> {
        return new Promise<T>((resolve, reject) => {
            if (signal?.aborted) {
                reject(new ApiError(0, 'Cancelled'));
                return;
            }
            const subscription = request.subscribe({
                next: resolve,
                error: (error: unknown) => {
                    const answer = error instanceof HttpErrorResponse ? answered?.(error) : undefined;
                    if (answer === undefined) reject(toApiError(error));
                    else resolve(answer);
                },
            });
            signal?.addEventListener(
                'abort',
                () => {
                    subscription.unsubscribe();
                    reject(new ApiError(0, 'Cancelled'));
                },
                { once: true },
            );
        });
    }
}

/** The header that the server's request guard needs on a change (a page of another site can't add it). */
function changing(): HttpHeaders {
    return new HttpHeaders().set('X-SFE-Request', '1');
}

function isUpload(body: unknown): body is SharedUpload {
    return typeof body === 'object' && body !== null && typeof (body as SharedUpload).received === 'number';
}
