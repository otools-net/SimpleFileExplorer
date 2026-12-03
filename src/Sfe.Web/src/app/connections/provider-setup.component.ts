import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { valueOf } from '../shared/events';
import { ProviderSetup, ProviderSetupField, ProviderTest } from '../core/models/connection.models';
import { SettingState } from '../core/models/setting.models';

/**
 * Administration › Connections › Providers, one kind: the settings of its app (Dropbox's app key, server settings
 * saved by their key), the return address to register at the provider, its app secret (typed here, never shown
 * again: only whether one is set), and a test. Built from what the server declares: nothing here is per provider
 * (agents/docs/features/connection-providers.md).
 */
@Component({
    selector: 'sfe-provider-setup',
    imports: [BusyDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'provider-setup' },
    templateUrl: './provider-setup.component.html',
})
export class ProviderSetupComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    readonly setup = input.required<ProviderSetup>();
    /** The server settings' states by key (locks); null when not known: every field editable. */
    readonly states = input<Record<string, SettingState> | null>(null);
    /** Something was saved: the page loads the kinds again. */
    readonly changed = output<void>();

    /** The fields typed and not saved yet, by setting key. */
    private readonly edits = signal<Record<string, string>>({});
    protected readonly fieldErrors = signal<Record<string, string>>({});
    protected readonly secret = signal('');
    protected readonly secretError = signal<string | null>(null);
    protected readonly result = signal<ProviderTest | null>(null);
    protected readonly busy = signal(false);
    protected readonly value = valueOf;

    protected fieldValue(field: ProviderSetupField): string {
        return this.edits()[field.key] ?? field.value ?? '';
    }

    protected editable(field: ProviderSetupField): boolean {
        return this.states()?.[field.key]?.editable ?? true;
    }

    protected edit(field: ProviderSetupField, value: string): void {
        this.edits.update((edits) => ({ ...edits, [field.key]: value }));
    }

    protected changedFields(): boolean {
        return this.setup().fields.some(
            (field) => (this.edits()[field.key] ?? field.value ?? '') !== (field.value ?? ''),
        );
    }

    protected async saveFields(): Promise<void> {
        this.fieldErrors.set({});
        const values = Object.fromEntries(
            this.setup()
                .fields.filter((field) => field.key in this.edits())
                .map((field) => [field.key, this.edits()[field.key].trim() || null]),
        );
        try {
            await whileBusy(this.busy, () => this.api.saveSettingChanges({ values }, 'server'));
            this.edits.set({});
            this.toasts.success($localize`Settings of ${this.setup().name}:provider: saved.`);
            this.changed.emit();
        } catch (error) {
            this.fieldErrors.set(errorsOf(error, Object.keys(values)));
        }
    }

    protected async copyAddress(): Promise<void> {
        await navigator.clipboard.writeText(this.setup().returnAddress);
        this.toasts.show($localize`Return address copied.`);
    }

    protected async saveSecret(): Promise<void> {
        this.secretError.set(null);
        try {
            await whileBusy(this.busy, () => this.api.setProviderSecret(this.setup().kind, this.secret()));
            // Never kept on the page once sent.
            this.secret.set('');
            this.toasts.show($localize`App secret saved.`);
            this.changed.emit();
        } catch (error) {
            this.secretError.set(
                error instanceof ApiError && error.errors
                    ? Object.values(error.errors).flat().join(' ')
                    : (error as Error).message,
            );
        }
    }

    protected async removeSecret(): Promise<void> {
        if (!confirm($localize`Remove the app secret? Sign-ins go on without it (PKCE).`)) return;
        await whileBusy(this.busy, () => this.api.removeProviderSecret(this.setup().kind));
        this.changed.emit();
    }

    protected async test(): Promise<void> {
        this.result.set(null);
        try {
            this.result.set(await whileBusy(this.busy, () => this.api.testProvider(this.setup().kind)));
        } catch (error) {
            this.result.set({ ok: false, message: (error as Error).message });
        }
    }
}

/** The errors of a settings save by key; one not naming a field goes under the first one sent. */
function errorsOf(error: unknown, keys: string[]): Record<string, string> {
    if (error instanceof ApiError && error.errors) {
        const named = Object.entries(error.errors).filter(([key]) => keys.includes(key));
        if (named.length > 0) return Object.fromEntries(named.map(([key, messages]) => [key, messages.join(' ')]));
    }
    return { [keys[0]]: (error as Error).message };
}
