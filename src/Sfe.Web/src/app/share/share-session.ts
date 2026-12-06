import { signal } from '@angular/core';
import { ApiError } from '../core/api/api-error';
import { SharedSummary } from './share.models';
import { SharedApi } from './shared-api';

/**
 * Where the page is: opening the link, asking its password, showing the share, or one of the pages that say why it
 * can't (`gone`: every 404, one page for unknown, ended, expired, paused and hidden; `busy`: too many wrong tries;
 * `error`: anything else).
 */
export type ShareState = 'opening' | 'password' | 'ready' | 'gone' | 'busy' | 'error';

/** Why the password is asked: the first time, after a wrong one, or again once the pass ended. */
export type PasswordReason = 'first' | 'wrong' | 'again';

/**
 * A guest's visit to a share: opens it with the token of the link (kept in memory and in the address's fragment
 * only), asks its password when needed, and opens it again when its pass ends (after 12 hours the routes answer 404):
 * every call of the share goes through `call`, which does that once before it gives up.
 */
export class ShareSession {
    readonly state = signal<ShareState>('opening');
    readonly share = signal<SharedSummary | null>(null);
    readonly passwordReason = signal<PasswordReason>('first');
    /** A password is being checked. */
    readonly checking = signal(false);

    constructor(
        private readonly api: SharedApi,
        private readonly token: string | null,
    ) {}

    /** Opens the link of the page; nothing to open (no token in the fragment) is the same as a share gone. */
    async start(): Promise<void> {
        if (!this.token) {
            this.state.set('gone');
            return;
        }
        await this.open(null);
    }

    /** The password typed on the password page. */
    async submitPassword(password: string): Promise<void> {
        this.checking.set(true);
        try {
            await this.open(password);
        } finally {
            this.checking.set(false);
        }
    }

    /**
     * Calls the share; a 404 may be its pass that ended: the link is opened again once (its password asked again when
     * it has one), then the call is made again. Rejects with the refusal otherwise (and the page says it is gone).
     */
    async call<T>(request: (id: number) => Promise<T>): Promise<T> {
        const id = this.share()?.id;
        if (id === undefined) throw new ApiError(404, 'Not open', null, 'share-gone');
        try {
            return await request(id);
        } catch (error) {
            if (!(error instanceof ApiError) || error.status !== 404) throw this.refused(error);
        }
        const again = await this.reopen();
        if (again === null) throw new ApiError(404, 'Gone', null, 'share-gone');
        try {
            return await request(again);
        } catch (error) {
            throw this.refused(error);
        }
    }

    /** The summary read again (the downloads left after a download). */
    async refresh(): Promise<void> {
        try {
            this.share.set(await this.call((id) => this.api.summary(id)));
        } catch {
            // The page already says why (`refused`), or keeps what it showed.
        }
    }

    /** Opens the link with `password`; sets the state from the answer. */
    private async open(password: string | null): Promise<void> {
        try {
            const opened = await this.api.open(this.token ?? '', password);
            if (opened.needsPassword || !opened.share) {
                this.state.set('password');
                return;
            }
            this.share.set(opened.share);
            this.state.set('ready');
        } catch (error) {
            if (error instanceof ApiError && error.type === 'wrong-password') {
                this.passwordReason.set('wrong');
                this.state.set('password');
            } else this.state.set(stateOf(error));
        }
    }

    /** Opens the link again after a 404; the share's id once it opened, null when it is gone or needs a password. */
    private async reopen(): Promise<number | null> {
        await this.open(null);
        if (this.state() === 'ready') return this.share()?.id ?? null;
        if (this.state() === 'password') this.passwordReason.set('again');
        return null;
    }

    /** A refusal the page shows as a whole page (gone); the error to throw on. */
    private refused(error: unknown): unknown {
        if (error instanceof ApiError && error.status === 404) this.state.set('gone');
        return error;
    }
}

/** The page that a failed opening shows. */
function stateOf(error: unknown): ShareState {
    if (!(error instanceof ApiError)) return 'error';
    if (error.status === 404 || error.status === 403) return 'gone';
    if (error.status === 429) return 'busy';
    return 'error';
}
