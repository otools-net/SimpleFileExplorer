import { ChangeDetectionStrategy, Component, computed, inject, OnInit, output, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api/api.service';
import { formatDate } from '../../core/format';
import { ToastService } from '../../core/feedback/toast.service';
import { valueOf } from '../../shared/events';
import { OwnPasskeys, PasskeyInfo } from './passkey.models';
import { createPasskey, passkeyBrowserError, passkeysSupported } from './webauthn';

/**
 * My account › Passkeys (agents/docs/features/passkeys.md): the account's passkeys, each renamed or removed, and a new
 * one added with a name. Adding and removing ask for the password again. When passkeys can't work here (not https,
 * another address than the server's public one, a browser without them), the page says why.
 */
@Component({
    selector: 'sfe-passkeys',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './passkeys.component.html',
})
export class PasskeysComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    /** Once a passkey is added. */
    readonly added = output();

    protected readonly status = signal<OwnPasskeys | null>(null);
    protected readonly name = signal('');
    protected readonly password = signal('');
    /** The passkey being renamed, and its new name. */
    protected readonly renaming = signal<number | null>(null);
    protected readonly newName = signal('');
    /** The passkey being removed (its password asked). */
    protected readonly removing = signal<number | null>(null);
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly busy = signal(false);
    protected readonly valueOf = valueOf;
    protected readonly formatDate = formatDate;

    /** Why passkeys can't be added here; null when they can. */
    protected readonly unavailable = computed(() => {
        const status = this.status();
        if (!passkeysSupported())
            return $localize`Passkeys need a secure page. Open SFE with an address that starts with https, or at \
localhost on the server's own computer.`;
        if (status?.problem) return status.problem;
        if (status?.origin && status.origin !== location.origin)
            return $localize`Passkeys work only at ${status.origin}:address:. Open SFE there to add or use them.`;
        return null;
    });

    ngOnInit(): void {
        void this.refresh();
    }

    protected async add(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            const options = await this.api.passkeyCreation(this.password());
            const credential = await createPasskey(options);
            const added = await this.api.addPasskey(this.name().trim(), credential);
            this.name.set('');
            this.password.set('');
            this.toasts.success($localize`Passkey ${added.name}:name: added.`);
            this.added.emit();
        });
    }

    protected startRename(passkey: PasskeyInfo): void {
        this.removing.set(null);
        this.renaming.set(passkey.id);
        this.newName.set(passkey.name);
    }

    protected async rename(event: Event, passkey: PasskeyInfo): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            await this.api.renamePasskey(passkey.id, this.newName().trim());
            this.renaming.set(null);
        });
    }

    protected startRemove(passkey: PasskeyInfo): void {
        this.renaming.set(null);
        this.removing.set(passkey.id);
        this.password.set('');
    }

    protected async remove(event: Event, passkey: PasskeyInfo): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            await this.api.removePasskey(passkey.id, this.password());
            this.removing.set(null);
            this.password.set('');
            this.toasts.success($localize`Passkey ${passkey.name}:name: removed.`);
        });
    }

    protected cancel(): void {
        this.renaming.set(null);
        this.removing.set(null);
        this.password.set('');
        this.errors.set({});
    }

    private async refresh(): Promise<void> {
        try {
            this.status.set(await this.api.ownPasskeys());
        } catch (error) {
            this.toasts.error($localize`Could not load your passkeys: ${(error as Error).message}:reason:`);
        }
    }

    /** Runs a change: its field errors shown under the fields, other failures in a toast; the list read again. */
    private async run(change: () => Promise<void>): Promise<void> {
        this.busy.set(true);
        this.errors.set({});
        try {
            await change();
        } catch (error) {
            if (error instanceof ApiError && error.errors)
                this.errors.set(
                    Object.fromEntries(Object.entries(error.errors).map(([key, texts]) => [key, texts.join(' ')])),
                );
            else this.toasts.error(passkeyBrowserError(error) ?? (error as Error).message);
        } finally {
            this.busy.set(false);
        }
        await this.refresh();
    }
}
