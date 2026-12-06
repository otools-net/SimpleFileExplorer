import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { inject, Injector } from '@angular/core';
import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { ApiError, problemType, toApiError } from './api-error';
import { params, QueryValue } from './api-query';
import { redirectAfterRefusal } from './api-redirect';
import { takeSetupLink } from '../setup-link';

/**
 * The base of every address of the server's API: requests, file addresses, the change feed. Relative, so the app also
 * works under a virtual directory; versioned (agents/docs/development/api-versioning.md): the unversioned `api/` paths
 * are old names the server still answers, never used by the client. `api/docs` (Swagger UI) has no version.
 */
export const API_BASE = 'api/v1/';

/** This tab, for the change feed: its own changes are not told back to it. */
export const TAB_ID = Math.random().toString(36).slice(2, 12);

/** The token of the link SFE opened this browser with at its first start (setup-link.ts); null without it. */
const SETUP_LINK = takeSetupLink();

/**
 * How the API is asked (the base of `Api`): the headers every request carries, and the answers as promises, with the
 * redirects some refusals call for.
 */
export abstract class ApiRequests {
    protected readonly http = inject(HttpClient);
    /** The router, asked for when a redirect is due (it needs the Api itself, through the pages). */
    private readonly injector = inject(Injector);

    /**
     * The library the page shows (`config`): sent with every request, so that a session switched to another
     * library meanwhile (in another tab) is noticed (409 `tenant-changed`: the page reloads).
     */
    tenantId: number | null = null;

    protected get<T>(
        url: string,
        query: Record<string, QueryValue> = {},
        signal?: AbortSignal,
        redirect = true,
    ): Promise<T> {
        return this.send(
            this.http.get<T>(API_BASE + url, { params: params(query), headers: this.headers(false) }),
            signal,
            redirect,
        );
    }

    /**
     * As `get`, for routes whose 409 is a refusal, not a state to show (a connection that can't be used:
     * `connection-needs-reconnecting`, `connection-unusable`...): it rejects as an `ApiError`, as other errors do.
     */
    protected getOrRefused<T>(url: string, query: Record<string, QueryValue>, signal?: AbortSignal): Promise<T> {
        const request = this.http.get<T>(API_BASE + url, { params: params(query), headers: this.headers(false) });
        return this.send(request, signal, true, false);
    }

    /** A change whose 409 is a refusal (a job running, a connection to sign in to again) rejects, as `getOrRefused`. */
    protected changeOrRefused<T>(method: 'POST' | 'PUT' | 'DELETE', url: string, body: unknown = null): Promise<T> {
        const request = this.http.request<T>(method, API_BASE + url, { body, headers: this.headers(true) });
        return this.send(request, undefined, true, false);
    }

    protected post<T>(url: string, body: unknown = null, signal?: AbortSignal, redirect = true): Promise<T> {
        return this.send(this.http.post<T>(API_BASE + url, body, { headers: this.headers(true) }), signal, redirect);
    }

    protected put<T>(url: string, body: unknown): Promise<T> {
        return this.send(this.http.put<T>(API_BASE + url, body, { headers: this.headers(true) }));
    }

    protected patch<T>(url: string, body: unknown): Promise<T> {
        return this.send(this.http.patch<T>(API_BASE + url, body, { headers: this.headers(true) }));
    }

    /**
     * A PUT that outlives the page (a tab closing, the app put away): `fetch` with `keepalive`, its answer and errors
     * ignored. `sendBeacon` can't carry the headers a change needs.
     */
    protected putOnLeave(url: string, body: unknown): void {
        const headers: Record<string, string> = { 'Content-Type': 'application/json' };
        const changes = this.headers(true);
        for (const name of changes.keys()) headers[name] = changes.get(name) ?? '';
        const request = { method: 'PUT', body: JSON.stringify(body), headers, keepalive: true };
        if (typeof fetch === 'function') fetch(API_BASE + url, request).catch(() => undefined);
    }

    /** A DELETE; `body` for one that takes it (a password typed again). */
    protected delete<T>(url: string, body?: unknown): Promise<T> {
        return this.send(this.http.delete<T>(API_BASE + url, { body, headers: this.headers(true) }));
    }

    /**
     * Requests changing something carry `X-SFE-Request`: a page of another site cannot add it without the server's
     * consent (CORS), so it cannot act with this browser's session.
     */
    protected headers(changes: boolean): HttpHeaders {
        // The change feed tells other tabs of this tab's changes, not this one.
        let headers = new HttpHeaders().set('X-SFE-Tab', TAB_ID);
        if (changes) headers = headers.set('X-SFE-Request', '1');
        if (this.tenantId !== null) headers = headers.set('X-SFE-Tenant', String(this.tenantId));
        // A new install is set up without the setup code only from the browser SFE opened (or its console's link).
        if (SETUP_LINK !== null) headers = headers.set('X-SFE-Setup-Link', SETUP_LINK);
        return headers;
    }

    /** The installation page's routes: the token of `checkInstallation` instead of a session. */
    protected installationHeaders(token: string, changes: boolean): HttpHeaders {
        return this.headers(changes).set('X-SFE-Installation', token);
    }

    /**
     * The response as a promise; aborting `signal` unsubscribes, which cancels the request. Unless `redirect` is
     * off, a request refused for want of a session (401) opens the sign-in page, one refused before the server is
     * set up (503 `setup-required`) the setup page. One refused while the install waits for its update (503
     * `migration-required`) always opens the update page: no other page works then; one refused because a Local server
     * answers its own computer only (403 `local-only`) always opens the page saying so. A 409 resolves with its body,
     * unless `resolve409` is off.
     */
    protected send<T>(request: Observable<T>, signal?: AbortSignal, redirect = true, resolve409 = true): Promise<T> {
        return new Promise<T>((resolve, reject) => {
            if (signal?.aborted) {
                reject(new ApiError(0, 'Cancelled'));
                return;
            }
            const subscription = request.subscribe({
                next: resolve,
                error: (error: unknown) => {
                    const type = problemType(error);
                    if (type === 'tenant-changed') {
                        // Another tab switched the session to another library: show that one.
                        location.reload();
                        reject(toApiError(error));
                    } else if (resolve409 && error instanceof HttpErrorResponse && error.status === 409)
                        resolve(error.error as T);
                    else {
                        if (
                            error instanceof HttpErrorResponse &&
                            (redirect || type === 'migration-required' || type === 'local-only')
                        )
                            redirectAfterRefusal(this.injector.get(Router), error.status, type);
                        reject(toApiError(error));
                    }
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
