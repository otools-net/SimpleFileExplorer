import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { valueOf } from '../shared/events';
import { formatTime } from '../core/format';

/** The account's own address, as `GET me/email` says. */
export interface OwnEmailStatus {
    email: string | null;
    /** An address waiting for the code mailed to it. */
    pending: string | null;
    /** When that code stops working. */
    pendingUntil: string | null;
    /** A local account (one of a sign-in directory has its address set by an administrator). */
    canSet: boolean;
    /** The server can send e-mail. */
    mailOn: boolean;
}

/**
 * My account › E-mail (plan 2.3): the account's address; a new one is given with the password, waits for the code
 * mailed to it, then replaces the old one (which is told); removed with the password.
 */
@Component({
    selector: 'sfe-own-email',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './own-email.component.html',
})
export class OwnEmailComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    protected readonly status = signal<OwnEmailStatus | null>(null);
    /** The form open: a new address, or removing it. */
    protected readonly mode = signal<'change' | 'remove' | null>(null);
    protected readonly email = signal('');
    protected readonly password = signal('');
    protected readonly code = signal('');
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly busy = signal(false);
    protected readonly valueOf = valueOf;
    protected readonly formatTime = formatTime;

    ngOnInit(): void {
        void this.refresh();
    }

    protected open(mode: 'change' | 'remove'): void {
        this.cancel();
        this.mode.set(mode);
    }

    protected cancel(): void {
        this.mode.set(null);
        this.email.set('');
        this.password.set('');
        this.errors.set({});
    }

    protected async begin(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            this.status.set(await this.api.beginOwnEmail(this.email().trim(), this.password()));
            this.cancel();
            this.code.set('');
        });
    }

    protected async confirm(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            this.status.set(await this.api.confirmOwnEmail(this.code().trim()));
            this.code.set('');
            this.toasts.success($localize`Your e-mail address is confirmed.`);
        });
    }

    protected async remove(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            this.status.set(await this.api.removeOwnEmail(this.password()));
            this.cancel();
            this.toasts.success($localize`Your e-mail address is removed.`);
        });
    }

    private async refresh(): Promise<void> {
        try {
            this.status.set(await this.api.ownEmail());
        } catch (error) {
            this.toasts.error($localize`Could not load your e-mail address: ${(error as Error).message}:reason:`);
        }
    }

    /** Runs a change, its field errors under the fields, others as a toast. */
    private async run(change: () => Promise<void>): Promise<void> {
        this.busy.set(true);
        this.errors.set({});
        try {
            await change();
        } catch (error) {
            if (error instanceof ApiError && error.errors) {
                this.errors.set(Object.fromEntries(Object.entries(error.errors).map(([k, v]) => [k, v.join(' ')])));
            } else {
                this.toasts.error($localize`Could not change your e-mail address: ${(error as Error).message}:reason:`);
            }
        } finally {
            this.busy.set(false);
        }
    }
}
