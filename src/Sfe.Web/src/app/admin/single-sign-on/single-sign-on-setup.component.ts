import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { SingleSignOnStatus, SingleSignOnTestResult } from '../admin.models';
import { Api, ApiError } from '../../core/api/api.service';
import { ToastService } from '../../core/feedback/toast.service';
import { SettingsForm } from '../../settings/settings-form.service';
import { BusyDirective, whileBusy } from '../../shared/busy.directive';
import { valueOf } from '../../shared/events';

/**
 * Administration › System › Single sign-on, under the settings: whether people can sign in with the provider (or what
 * is missing), the address to register at the provider, the client secret (typed here, never shown again: only where
 * it comes from), and a test of the provider with the settings saved (agents/docs/features/single-sign-on.md). Read
 * again each time the settings are saved.
 */
@Component({
    selector: 'sfe-single-sign-on-setup',
    imports: [BusyDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'single-sign-on-setup settings-form' },
    templateUrl: './single-sign-on-setup.component.html',
})
export class SingleSignOnSetupComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly form = inject(SettingsForm);

    protected readonly status = signal<SingleSignOnStatus | null>(null);
    protected readonly secret = signal('');
    protected readonly secretError = signal<string | null>(null);
    protected readonly result = signal<SingleSignOnTestResult | null>(null);
    protected readonly busy = signal(false);
    protected readonly value = valueOf;

    constructor() {
        // Loaded, then again once a save leaves nothing unsaved: the status follows the settings saved.
        effect(() => {
            if (this.form.loaded() && !this.form.changed()) untracked(() => void this.load());
        });
    }

    protected async saveSecret(): Promise<void> {
        this.secretError.set(null);
        try {
            await whileBusy(this.busy, () => this.api.setSingleSignOnSecret(this.secret()));
            // Never kept on the page once sent.
            this.secret.set('');
            this.toasts.show($localize`Client secret saved.`);
            await this.load();
        } catch (error) {
            this.secretError.set(messageOf(error));
        }
    }

    protected async removeSecret(): Promise<void> {
        if (!confirm($localize`Remove the client secret? If the provider needs it, nobody can sign in with it.`)) {
            return;
        }
        await whileBusy(this.busy, () => this.api.removeSingleSignOnSecret());
        await this.load();
    }

    protected async test(): Promise<void> {
        this.result.set(null);
        try {
            this.result.set(await whileBusy(this.busy, () => this.api.testSingleSignOn()));
        } catch (error) {
            this.result.set({ ok: false, error: messageOf(error), passed: [] });
        }
    }

    protected async copyRedirect(address: string): Promise<void> {
        try {
            await navigator.clipboard.writeText(address);
            this.toasts.show($localize`Address copied.`);
        } catch {
            this.toasts.show($localize`The browser didn't let SFE copy the address. Select it and copy it yourself.`);
        }
    }

    private async load(): Promise<void> {
        try {
            this.status.set(await this.api.singleSignOnStatus());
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
