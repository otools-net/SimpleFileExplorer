import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Api, redirected } from '../core/api/api.service';
import { ThemeService } from '../core/browser/theme.service';
import { ConfigService } from '../core/config.service';
import { ActivityLine } from '../core/models/activity.models';
import { Rights } from '../core/rights';
import { ListingStore } from '../library/listing.store';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { IconComponent } from '../shared/icon.component';
import { ActivityLineComponent } from './activity-line.component';
import { kindChoices } from './activity-texts';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';

/** Lines read at a time. */
export const ACTIVITY_PAGE_SIZE = 50;

/**
 * `activity`: what was added, moved, renamed, deleted and tagged in the space, newest first, or in one folder and the
 * folders below it (`?path=`), of some kinds only (`?kinds=`); each line as the reader may see it, grouped by the
 * server (agents/docs/features/activity.md). Pages by key: **Show more** reads the next one.
 */
@Component({
    selector: 'sfe-activity-page',
    imports: [RouterLink, IconComponent, EmptyStateComponent, ActivityLineComponent, BrandMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'dashboard-page activity-page' },
    templateUrl: './activity-page.component.html',
    styleUrl: '../../styles/activity.css',
})
export class ActivityPageComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly title = inject(Title);
    private readonly route = inject(ActivatedRoute);
    private readonly router = inject(Router);
    private readonly store = inject(ListingStore);

    protected readonly problem = signal<string | null>(null);
    protected readonly loaded = signal(false);
    protected readonly lines = signal<ActivityLine[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    protected readonly next = signal<string | null>(null);
    protected readonly path = signal('');
    protected readonly kinds = signal('');
    protected readonly choices = kindChoices();
    protected readonly emptyText = $localize`When files are added, moved, renamed, deleted or tagged in the folders \
that you can see, they show here.`;
    protected readonly canRead = computed(() => this.config.can(Rights.viewActivity));

    private abort: AbortController | null = null;

    constructor() {
        inject(DestroyRef).onDestroy(() => this.abort?.abort());
    }

    async ngOnInit(): Promise<void> {
        this.title.setTitle($localize`Activity – SFE`);
        try {
            const config = this.config.config() ?? (await this.config.load());
            this.theme.setDefault(config.theme);
        } catch (error) {
            if (!redirected(error)) this.problem.set((error as Error).message);
            return;
        }
        this.loaded.set(true);
        this.route.queryParamMap.subscribe((query) => {
            this.path.set(query.get('path') ?? '');
            this.kinds.set(query.get('kinds') ?? '');
            if (this.canRead()) void this.load(false);
        });
    }

    protected folderParams(path: string) {
        return this.store.libraryParams(path);
    }

    /** Shows the kinds chosen, in the address too (a reload or a link keeps them). */
    protected choose(kinds: string): void {
        void this.router.navigate([], { queryParams: { kinds: kinds || null }, queryParamsHandling: 'merge' });
    }

    /** The next page, after the lines shown. */
    protected more(): Promise<void> {
        return this.load(true);
    }

    private async load(more: boolean): Promise<void> {
        this.abort?.abort();
        const abort = (this.abort = new AbortController());
        this.state.set('loading');
        try {
            const page = await this.api.activity(
                {
                    path: this.path(),
                    kinds: this.kinds(),
                    before: more ? this.next() : null,
                    limit: ACTIVITY_PAGE_SIZE,
                },
                abort.signal,
            );
            this.lines.set(more ? [...this.lines(), ...page.items] : page.items);
            this.next.set(page.next);
            this.state.set('ready');
        } catch (error) {
            if (abort.signal.aborted || redirected(error)) return;
            this.state.set('failed');
        }
    }
}
