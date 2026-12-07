import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    inject,
    signal,
    untracked,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { OwnQuota, StorageUsage } from '../library.models';
import { ChangeFeed } from '../change-feed.service';
import { ListingStore } from '../listing.store';
import { homeUsage, StoragePlace, storageHint, storageLevel, storageLine, usedShare } from './storage-texts';

/** `folder` is `home` or inside it (root-relative paths, '' for the root). */
function isInside(folder: string, home: string): boolean {
    return home === '' || folder === home || folder.startsWith(`${home}/`);
}

/** How often the space is read again while the page is shown (the server keeps it two minutes). */
export const STORAGE_REFRESH_MS = 5 * 60_000;

/** After a change made through SFE, the space is read again this long after the changes stop (a job's many). */
export const STORAGE_CHANGE_DELAY_MS = 2_000;

/**
 * The sidebar's storage bar: the space used and free where the files listed are kept, the disk holding the library
 * folder shown (a junction in the library may lead to another disk) or the account of the connection shown; orange
 * from 85 % used, red from 95 %. Read when the place or the library folder changes, after files were changed there
 * through SFE (`ChangeFeed.spaceChanges`), then every few minutes while the page is shown; hidden when it can't be
 * read (a connection to sign in to again).
 */
@Component({
    selector: 'sfe-storage-bar',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'storage-bar',
        '[hidden]': '!usage()',
        '[class.nearly-full]': "level() === 'nearly-full'",
        '[class.full]': "level() === 'full'",
        '[attr.title]': 'hint()',
        '(document:visibilitychange)': 'readIfDue()',
    },
    template: `
        @if (percent(); as percent) {
            <div
                class="storage-meter"
                role="meter"
                aria-valuemin="0"
                aria-valuemax="100"
                [attr.aria-valuenow]="percent"
                [attr.aria-label]="hint()"
            >
                <span [style.width.%]="percent"></span>
            </div>
        }
        <span class="storage-line">{{ line() }}</span>
    `,
})
export class StorageBarComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);

    private readAt = 0;
    private sequence = 0;
    private changeTimer: ReturnType<typeof setTimeout> | undefined;

    /** What the disk or the connection's account told. */
    private readonly measured = signal<StorageUsage | null>(null);
    /** The account's home folder and its limit (agents/docs/features/quotas.md); null until read, or for none. */
    private readonly quota = signal<OwnQuota | null>(null);
    /** Inside the account's home folder with a limit, the bar shows the limit instead of the disk. */
    private readonly inHome = computed(() => {
        const home = this.quota()?.home;
        const folder = this.folder();
        return this.connection() === null && home != null && homeUsage(this.quota()) !== null && isInside(folder, home);
    });
    protected readonly usage = computed(() => (this.inHome() ? homeUsage(this.quota()) : this.measured()));

    /** The connection shown; null in the library. */
    private readonly connection = computed(() => this.config.place()?.id ?? null);
    /** The library folder shown ('' for its root, a connection or a search everywhere). */
    private readonly folder = computed(() => {
        const route = this.store.route();
        return this.connection() !== null || route.all ? '' : route.path;
    });
    private readonly share = computed(() => {
        const usage = this.usage();
        return usage ? usedShare(usage) : null;
    });
    protected readonly level = computed(() => storageLevel(this.share()));
    /** The share used in whole percent, at least 1 so that a little is seen; null without a total. */
    protected readonly percent = computed(() => {
        const share = this.share();
        return share === null ? null : Math.max(1, Math.round(share * 100));
    });
    protected readonly line = computed(() => {
        const usage = this.usage();
        return usage ? storageLine(usage) : '';
    });
    protected readonly hint = computed(() => {
        const usage = this.usage();
        return usage ? storageHint(usage, this.place()) : '';
    });

    private readonly place = computed<StoragePlace>(() => {
        if (this.connection() !== null) return { kind: 'connection', name: this.config.place()?.name ?? '' };
        return this.inHome() ? { kind: 'home' } : { kind: 'disk' };
    });

    constructor() {
        effect(() => {
            const connection = this.connection();
            const folder = this.folder();
            untracked(() => void this.read(connection, folder));
        });
        const feed = inject(ChangeFeed);
        let seen = untracked(() => feed.spaceChanges());
        effect(() => {
            const changes = feed.spaceChanges();
            if (changes === seen) return;
            seen = changes;
            clearTimeout(this.changeTimer);
            this.changeTimer = setTimeout(
                () => void this.read(this.connection(), this.folder()),
                STORAGE_CHANGE_DELAY_MS,
            );
        });
        const timer = setInterval(() => this.readIfDue(), STORAGE_REFRESH_MS);
        inject(DestroyRef).onDestroy(() => {
            clearInterval(timer);
            clearTimeout(this.changeTimer);
        });
    }

    /** Read again when the page is shown and the last read is old; nothing while it is hidden. */
    protected readIfDue(): void {
        if (document.visibilityState === 'visible' && Date.now() - this.readAt >= STORAGE_REFRESH_MS)
            void this.read(this.connection(), this.folder());
    }

    private async read(connection: number | null, folder: string): Promise<void> {
        const request = ++this.sequence;
        this.readAt = Date.now();
        if (connection === null && !this.config.can(Rights.browse)) {
            this.measured.set(null);
            return;
        }
        if (connection === null) void this.readQuota();
        try {
            const usage = await this.api.storage(connection, folder);
            if (request === this.sequence) this.measured.set(usage);
        } catch {
            if (request === this.sequence) this.measured.set(null);
        }
    }

    /** The account's home folder and its limit, read beside the disk; kept as it was when the read fails. */
    private async readQuota(): Promise<void> {
        if (!this.config.user()) return;
        try {
            this.quota.set(await this.api.ownQuota());
        } catch {
            // The disk is shown meanwhile.
        }
    }
}
