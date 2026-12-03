import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';

/** A signed-in session of an account, as `GET me/sessions` lists it. */
export interface SessionRow {
    id: string;
    created: string;
    lastUsed: string;
    address: string | null;
    browser: string | null;
    /** The session of this very browser. */
    current: boolean;
}

/**
 * The sessions of an account (audit B6), the last used first: browser, address, last use, each with End. Without
 * `account`, the signed-in account's own (My account › Password: "this browser" can't be ended here, Sign out does
 * it); with one, an administrator's view of another account (the account editor).
 */
@Component({
    selector: 'sfe-sessions',
    imports: [DatePipe],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <ul class="sessions">
            @for (session of sessions(); track session.id) {
                <li class="session">
                    <span class="session-browser">{{ session.browser ?? unknownBrowser }}</span>
                    <span class="muted" translate="no">{{ session.address }}</span>
                    <span class="muted" i18n>last used {{ session.lastUsed | date: 'short' }}</span>
                    @if (session.current) {
                        <span class="session-current" i18n>This browser</span>
                    } @else {
                        <button
                            type="button"
                            class="button"
                            title="End this session: that browser must sign in again"
                            i18n-title
                            (click)="end(session)"
                            i18n
                        >End</button>
                    }
                </li>
            } @empty {
                <li class="muted" i18n>No session.</li>
            }
        </ul>
    `,
})
export class SessionsComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    /** Another account (an administrator's view); none for one's own. */
    readonly account = input<number | null>(null);

    protected readonly sessions = signal<SessionRow[]>([]);
    protected readonly unknownBrowser = $localize`An unknown browser`;

    constructor() {
        effect(() => void this.load(this.account()));
    }

    /** Lists the sessions again (after Sign out everywhere). */
    async load(account = this.account()): Promise<void> {
        try {
            this.sessions.set(
                account === null ? await this.api.ownSessions() : await this.api.accountSessions(account),
            );
        } catch (error) {
            this.toasts.error($localize`Could not list the sessions: ${(error as Error).message}:reason:`);
        }
    }

    protected async end(session: SessionRow): Promise<void> {
        const account = this.account();
        try {
            if (account === null) await this.api.endOwnSession(session.id);
            else await this.api.endAccountSession(account, session.id);
            this.sessions.update((shown) => shown.filter((each) => each.id !== session.id));
            this.toasts.success($localize`The session ended: that browser must sign in again.`);
        } catch (error) {
            this.toasts.error($localize`Could not end the session: ${(error as Error).message}:reason:`);
        }
    }
}
