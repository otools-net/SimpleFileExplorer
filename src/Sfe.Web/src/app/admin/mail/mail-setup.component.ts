import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { MailStatus, MailTestResult } from '../admin.models';
import { Api, ApiError } from '../../core/api/api.service';
import { ToastService } from '../../core/feedback/toast.service';
import { SettingsForm } from '../../settings/settings-form.service';
import { BusyDirective, whileBusy } from '../../shared/busy.directive';
import { valueOf } from '../../shared/events';

/**
 * Administration › System › E-mail, under the settings: whether mail can go with what is saved (or what is missing),
 * the SMTP password (typed here, never shown again: only where it comes from), and a test message sent at once whose
 * answer is the SMTP server's (agents/docs/features/mail.md). Read again each time the settings are saved.
 */
@Component({
    selector: 'sfe-mail-setup',
    imports: [BusyDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'mail-setup settings-form' },
    templateUrl: './mail-setup.component.html',
})
export class MailSetupComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly form = inject(SettingsForm);

    protected readonly status = signal<MailStatus | null>(null);
    protected readonly password = signal('');
    protected readonly passwordError = signal<string | null>(null);
    protected readonly to = signal('');
    protected readonly result = signal<MailTestResult | null>(null);
    protected readonly busy = signal(false);
    protected readonly value = valueOf;

    constructor() {
        // Loaded, then again once a save leaves nothing unsaved: the status follows the settings saved.
        effect(() => {
            if (this.form.loaded() && !this.form.changed()) untracked(() => void this.load());
        });
    }

    protected async savePassword(): Promise<void> {
        this.passwordError.set(null);
        try {
            await whileBusy(this.busy, () => this.api.setMailPassword(this.password()));
            // Never kept on the page once sent.
            this.password.set('');
            this.toasts.show($localize`SMTP password saved.`);
            await this.load();
        } catch (error) {
            this.passwordError.set(messageOf(error));
        }
    }

    protected async removePassword(): Promise<void> {
        if (!confirm($localize`Remove the SMTP password? Mail that needs it stops until one is set again.`)) return;
        await whileBusy(this.busy, () => this.api.removeMailPassword());
        await this.load();
    }

    protected async test(): Promise<void> {
        this.result.set(null);
        try {
            this.result.set(await whileBusy(this.busy, () => this.api.testMail(this.to().trim())));
        } catch (error) {
            this.result.set({ sent: false, error: messageOf(error) });
        }
    }

    private async load(): Promise<void> {
        try {
            this.status.set(await this.api.mailStatus());
        } catch {
            this.status.set(null);
        }
    }
}

function messageOf(error: unknown): string {
    return error instanceof ApiError && error.errors
        ? Object.values(error.errors).flat().join(' ')
        : (error as Error).message;
}
