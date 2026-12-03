import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { formatDate, formatTime } from '../core/format';

/** The account the editor shows: what its reset needs. */
export interface ResetTarget {
    id: number;
    name: string;
    /** It has a confirmed e-mail address: a reset can be mailed. */
    hasAddress: boolean;
}

/** A code made to hand over, shown once. */
interface HandedCode {
    code: string;
    expires: string;
    /** The sign-in page's reset form, filled in. */
    link: string;
}

/**
 * The account editor's resets by an administrator (plan 4.2): a reset code mailed to the account, or one made here to
 * hand over (24 hours), with the link of the sign-in page that takes it. The person chooses their own password: the
 * administrator never learns it.
 */
@Component({
    selector: 'sfe-account-reset',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './account-reset.component.html',
})
export class AccountResetComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    readonly account = input.required<ResetTarget>();

    protected readonly handed = signal<HandedCode | null>(null);
    protected readonly busy = signal(false);
    protected readonly formatDate = formatDate;
    protected readonly formatTime = formatTime;

    protected async sendMail(): Promise<void> {
        const { id, name } = this.account();
        await this.run(async () => {
            await this.api.resetAccountPassword(id, true);
            this.toasts.success($localize`A reset code was sent to the address of ${name}:name:.`);
        });
    }

    protected async makeCode(): Promise<void> {
        const { id, name } = this.account();
        await this.run(async () => {
            // Asked without mail, the server answers with the code to hand over.
            const { code, expires } = await this.api.resetAccountPassword(id, false);
            if (!code || !expires) return;
            const fragment = `u=${encodeURIComponent(name)}&c=${code}`;
            this.handed.set({
                code,
                expires,
                link: new URL(`reset#${fragment}`, document.baseURI).href,
            });
        });
    }

    protected async copy(text: string): Promise<void> {
        try {
            await navigator.clipboard.writeText(text);
            this.toasts.success($localize`Copied.`);
        } catch {
            this.toasts.error($localize`Could not copy: select the text and copy it.`);
        }
    }

    private async run(call: () => Promise<void>): Promise<void> {
        this.busy.set(true);
        try {
            await call();
        } catch (error) {
            this.toasts.error($localize`Could not reset the password: ${(error as Error).message}:reason:`);
        } finally {
            this.busy.set(false);
        }
    }
}
