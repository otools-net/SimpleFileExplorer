import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';

/**
 * Sign out everywhere (audit B6): every session of an account ends at once (its browsers and devices, its external
 * player and Flash links); its access tokens stay. Without `account`, the signed-in account's own, whose session here
 * is renewed by the server; with one, an administrator's action on another account (My account › Password, the
 * account editor). Asks first.
 */
@Component({
    selector: 'sfe-sign-out-everywhere',
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <div class="field sign-out-everywhere">
            <button
                type="button"
                class="button"
                title="End every session of this account, on every browser and device"
                i18n-title
                [disabled]="busy()"
                (click)="run()"
                i18n
            >Sign out everywhere</button>
            <span class="field-hint" i18n>Its browsers and devices must sign in again, and the links it gave to
                external players stop working. Its access tokens keep working: revoke them on their page.</span>
        </div>
    `,
})
export class SignOutEverywhereComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    /** Another account (an administrator's action); none for one's own. */
    readonly account = input<{ id: number; name: string } | null>(null);
    /** Once the sessions ended (a list of them shows them again). */
    readonly done = output();

    protected readonly busy = signal(false);

    protected async run(): Promise<void> {
        const account = this.account();
        const question = account
            ? $localize`Sign ${account.name}:name: out on every browser and device?`
            : $localize`Sign out on every other browser and device? This one stays signed in.`;
        if (!confirm(question)) return;
        this.busy.set(true);
        try {
            if (account) await this.api.signOutAccount(account.id);
            else await this.api.signOutEverywhere();
            this.toasts.success(
                account
                    ? $localize`${account.name}:name: is signed out everywhere.`
                    : $localize`Signed out on your other browsers and devices.`,
            );
            this.done.emit();
        } catch (error) {
            this.toasts.error($localize`Could not sign out everywhere: ${(error as Error).message}:reason:`);
        } finally {
            this.busy.set(false);
        }
    }
}
