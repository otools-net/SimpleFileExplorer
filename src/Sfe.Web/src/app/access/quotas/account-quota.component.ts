import {
    ChangeDetectionStrategy,
    Component,
    computed,
    inject,
    input,
    OnInit,
    signal,
    ViewEncapsulation,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { formatSize } from '../../core/format';
import { valueOf } from '../../shared/events';
import { QuotaView } from '../access.models';
import { gigabytesOf, megabytesOf, modeOf, QuotaMode } from './quota-parts';

/**
 * An account's storage limit in one space, in the account editor (agents/docs/features/quotas.md): the space's
 * default, no limit, or its own, with what its home folder holds. Saved by the editor (`save`) with the account.
 */
@Component({
    selector: 'sfe-account-quota',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'account-quota' },
    templateUrl: './account-quota.component.html',
    styleUrl: '../../../styles/quotas.css',
    encapsulation: ViewEncapsulation.None,
})
export class AccountQuotaComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);

    readonly account = input.required<number>();
    readonly space = input.required<number>();

    protected readonly view = signal<QuotaView | null>(null);
    protected readonly defaultMegabytes = signal<number | null>(null);
    protected readonly mode = signal<QuotaMode>('default');
    protected readonly gigabytes = signal('');
    protected readonly error = signal<string | null>(null);
    protected readonly valueOf = valueOf;

    /** The space of the request, or another one named for server administrators. */
    private readonly tenant = computed(() => (this.space() === this.config.tenant()?.id ? null : this.space()));

    protected readonly defaultLabel = computed(() => {
        const megabytes = this.defaultMegabytes();
        return megabytes
            ? $localize`The space's default (${formatSize(megabytes * 1024 * 1024)}:size:)`
            : $localize`The space's default (no limit)`;
    });
    protected readonly holds = computed(() => {
        const view = this.view();
        if (!view) return '';
        if (view.home === null) return $localize`This account has no home folder in this space, so no limit applies.`;
        if (view.usedBytes === null) return $localize`Its home folder “${view.home}:home:” is not counted yet.`;
        return $localize`Its home folder “${view.home}:home:” holds ${formatSize(view.usedBytes)}:size:.`;
    });

    async ngOnInit(): Promise<void> {
        try {
            const list = await this.api.quotas(this.tenant());
            const view = list.accounts.find((account) => account.userId === this.account()) ?? null;
            this.defaultMegabytes.set(list.defaultMegabytes);
            this.view.set(view);
            this.mode.set(modeOf(view?.ownLimitMegabytes ?? null));
            this.gigabytes.set(gigabytesOf(view?.ownLimitMegabytes ?? null));
        } catch {
            this.view.set(null);
        }
    }

    protected choose(mode: string): void {
        this.mode.set(mode as QuotaMode);
        this.error.set(null);
    }

    /** Saves the limit chosen when it changed; false (and a message shown) when the size typed isn't one. */
    async save(): Promise<boolean> {
        const view = this.view();
        if (!view) return true;
        const chosen = this.chosen();
        if (chosen === undefined) {
            this.error.set($localize`Type a size in gigabytes, larger than 0.`);
            return false;
        }
        if (chosen === view.ownLimitMegabytes) return true;
        this.view.set(await this.api.setQuota(view.userId, chosen, this.tenant()));
        return true;
    }

    /** The limit to send: null for the default, 0 for none, megabytes for its own; undefined when not valid. */
    private chosen(): number | null | undefined {
        switch (this.mode()) {
            case 'default':
                return null;
            case 'none':
                return 0;
            default:
                return megabytesOf(this.gigabytes()) ?? undefined;
        }
    }
}
