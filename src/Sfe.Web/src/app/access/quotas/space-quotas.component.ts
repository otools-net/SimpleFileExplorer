import {
    ChangeDetectionStrategy,
    Component,
    computed,
    inject,
    input,
    output,
    signal,
    ViewEncapsulation,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ToastService } from '../../core/feedback/toast.service';
import { valueOf } from '../../shared/events';
import { HelpComponent } from '../../shared/help.component';
import { QuotaList } from '../access.models';
import { gigabytesOf, megabytesOf } from './quota-parts';

/**
 * The storage limit of each home folder in the space shown on Accounts (agents/docs/features/quotas.md), unless an
 * account has its own, and the button that counts the home folders again from the index.
 */
@Component({
    selector: 'sfe-space-quotas',
    imports: [HelpComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'space-quotas' },
    templateUrl: './space-quotas.component.html',
    styleUrl: '../../../styles/quotas.css',
    encapsulation: ViewEncapsulation.None,
})
export class SpaceQuotasComponent {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);

    /** The space's storage, as the accounts page loaded it. */
    readonly list = input.required<QuotaList>();
    readonly changed = output<QuotaList>();

    protected readonly typed = signal<string | null>(null);
    protected readonly saving = signal(false);
    protected readonly valueOf = valueOf;

    /** What the field shows: what was typed, else the saved default. */
    protected readonly gigabytes = computed(() => this.typed() ?? gigabytesOf(this.list().defaultMegabytes));

    protected async saveDefault(event?: Event): Promise<void> {
        event?.preventDefault();
        const text = this.gigabytes().trim();
        const megabytes = text === '' ? null : megabytesOf(text);
        if (text !== '' && megabytes === null) {
            this.toasts.error($localize`Type a size in gigabytes, larger than 0, or leave the field empty.`);
            return;
        }
        this.saving.set(true);
        try {
            const list = await this.api.setDefaultQuota(megabytes);
            this.typed.set(null);
            this.toasts.show(
                megabytes === null
                    ? $localize`Home folders have no default limit now.`
                    : $localize`Each home folder may now hold ${text}:size: GB, unless an account has its own limit.`,
            );
            this.changed.emit(list);
        } catch (error) {
            this.toasts.error($localize`Could not save the limit: ${(error as Error).message}:reason:`);
        } finally {
            this.saving.set(false);
        }
    }

    protected async countAgain(): Promise<void> {
        try {
            await this.api.countQuotas();
            this.toasts.show($localize`SFE is counting the home folders again. The numbers update in a moment.`);
        } catch (error) {
            this.toasts.error($localize`Could not count again: ${(error as Error).message}:reason:`);
        }
    }
}
