import { ChangeDetectionStrategy, Component, inject, OnInit, output, signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { valueOf } from '../shared/events';

/** Whether the account's second step is on, as `GET me/second-step` says. */
export interface SecondStepStatus {
    on: boolean;
    recoveryCodesLeft: number | null;
}

/** A second step being set up: its secret as people type it, and the address of its QR code. */
export interface SecondStepSetup {
    secret: string;
    address: string;
}

/** The QR code of an otpauth address, drawn here (no external service): the `qrcode` package, loaded when needed. */
async function qrCode(address: string): Promise<string> {
    // A CommonJS package: bundled, its functions may sit under `default`.
    const loaded = await import('qrcode');
    const toDataURL = loaded.toDataURL ?? loaded.default.toDataURL;
    return toDataURL(address, { margin: 2, width: 220, errorCorrectionLevel: 'M' });
}

/**
 * My account › Second step at sign-in (audit B3, plan 5.3c): turned on with an authenticator app (its QR
 * code, or the secret typed), confirmed with a code, then ten recovery codes shown once; turned off with the password
 * and a code.
 */
@Component({
    selector: 'sfe-second-step',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './second-step.component.html',
})
export class SecondStepComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    /** Once it is on and its recovery codes were kept. */
    readonly turnedOn = output();

    protected readonly status = signal<SecondStepStatus | null>(null);
    protected readonly setup = signal<SecondStepSetup | null>(null);
    protected readonly qr = signal<string | null>(null);
    protected readonly recoveryCodes = signal<string[] | null>(null);
    protected readonly turningOff = signal(false);
    protected readonly code = signal('');
    protected readonly password = signal('');
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly busy = signal(false);
    protected readonly valueOf = valueOf;

    ngOnInit(): void {
        void this.refresh();
    }

    protected async begin(): Promise<void> {
        await this.run(async () => {
            const setup = await this.api.beginSecondStep();
            this.setup.set(setup);
            this.qr.set(await qrCode(setup.address));
        });
    }

    protected async confirm(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            const confirmed = await this.api.confirmSecondStep(this.code().trim());
            this.recoveryCodes.set(confirmed.recoveryCodes);
            this.setup.set(null);
            this.qr.set(null);
            this.code.set('');
            await this.refresh();
        });
    }

    protected async turnOff(event: Event): Promise<void> {
        event.preventDefault();
        await this.run(async () => {
            await this.api.turnOffSecondStep(this.password(), this.code().trim());
            this.turningOff.set(false);
            this.password.set('');
            this.code.set('');
            this.toasts.success($localize`The second step is off: your password alone signs you in.`);
            await this.refresh();
        });
    }

    protected cancel(): void {
        this.setup.set(null);
        this.qr.set(null);
        this.turningOff.set(false);
        this.code.set('');
        this.password.set('');
        this.errors.set({});
    }

    protected keptCodes(): void {
        this.recoveryCodes.set(null);
        this.turnedOn.emit();
    }

    protected async copyCodes(): Promise<void> {
        try {
            await navigator.clipboard.writeText((this.recoveryCodes() ?? []).join('\n'));
            this.toasts.success($localize`Recovery codes copied.`);
        } catch {
            this.toasts.error($localize`Could not copy: select the codes and copy them.`);
        }
    }

    private async refresh(): Promise<void> {
        try {
            this.status.set(await this.api.secondStepStatus());
        } catch (error) {
            this.toasts.error($localize`Could not load the second step: ${(error as Error).message}:reason:`);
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
                this.toasts.error($localize`Could not change the second step: ${(error as Error).message}:reason:`);
            }
        } finally {
            this.busy.set(false);
        }
    }
}
