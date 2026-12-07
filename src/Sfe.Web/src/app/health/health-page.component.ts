import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal, WritableSignal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Params, RouterLink } from '@angular/router';
import { redirected } from '../core/api/api.service';
import { ThemeService } from '../core/browser/theme.service';
import { ConfigService } from '../core/config.service';
import { icu } from '../core/i18n/icu';
import { Rights } from '../core/rights';
import { SearchCount, SearchCounts } from '../library/quick-links/search-counts';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { IconComponent } from '../shared/icon.component';
import { HealthCheck, healthCheckParams, healthChecks } from './health-checks';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';

/** A search of the page, and its count once read (`failed` when it couldn't be). */
interface HealthRow {
    check: HealthCheck;
    params: Params;
    count: WritableSignal<SearchCount | 'failed' | null>;
}

/**
 * `health`: Library health, ready-made searches for what usually needs tidying (temporary files, empty files,
 * unreadable media, wrong extensions, refused names, the biggest files), each with its number of matches and opening
 * in the listing, where they can be selected and deleted. The counts are the search's own capped counts, read one
 * after the other when the page opens (agents/docs/features/library-health.md).
 */
@Component({
    selector: 'sfe-health-page',
    imports: [RouterLink, IconComponent, EmptyStateComponent, BrandMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'dashboard-page health-page' },
    templateUrl: './health-page.component.html',
})
export class HealthPageComponent implements OnInit {
    private readonly config = inject(ConfigService);
    private readonly theme = inject(ThemeService);
    private readonly title = inject(Title);
    private readonly counts = inject(SearchCounts);

    protected readonly problem = signal<string | null>(null);
    protected readonly loaded = signal(false);
    protected readonly rows: HealthRow[] = healthChecks().map((check) => ({
        check,
        params: healthCheckParams(check),
        count: signal(null),
    }));

    protected readonly canSearch = computed(() => this.config.can(Rights.browse));
    protected readonly canSeeDuplicates = computed(() => this.config.can(Rights.duplicates));

    async ngOnInit(): Promise<void> {
        this.title.setTitle($localize`Library health – SFE`);
        try {
            const config = this.config.config() ?? (await this.config.load());
            this.theme.setDefault(config.theme);
        } catch (error) {
            if (!redirected(error)) this.problem.set((error as Error).message);
            return;
        }
        this.loaded.set(true);
        if (this.canSearch()) await this.countAll();
    }

    protected countText(count: SearchCount): string {
        return `${count.count.toLocaleString()}${count.capped ? '+' : ''}`;
    }

    protected countTitle(count: SearchCount): string {
        return count.capped
            ? icu($localize`{count, plural, one {# file or more found} other {# files or more found}}.`, {
                  count: count.count,
              })
            : icu($localize`{count, plural, one {# file found} other {# files found}}.`, { count: count.count });
    }

    /** One search after the other: each may read the whole index, so the server never runs them all at once. */
    private async countAll(): Promise<void> {
        for (const row of this.rows) {
            try {
                row.count.set(await this.counts.count({ path: '', query: row.check.query }));
            } catch {
                row.count.set('failed');
            }
        }
    }
}
