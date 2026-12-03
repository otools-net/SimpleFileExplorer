import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { Api } from '../core/api/api.service';
import { formatDate } from '../core/format';
import { SyncJobView, SyncListItem } from '../core/models/sync.models';
import { SheetComponent } from '../shared/sheet.component';
import { ACTION_NAMES, itemDetail } from './sync-texts';

/**
 * A sync job's last dry run, in a sheet: how it went, then what the run would copy, replace, delete or leave alone,
 * a page at a time (`next`); a dry run still going is read again when asked.
 */
@Component({
    selector: 'sfe-sync-dry-run',
    imports: [SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <sfe-sheet #sheet [heading]="heading()" [subtitle]="subtitle()" [wide]="true">
            @if (problem(); as problem) {
                <p class="form-error">{{ problem }}</p>
            } @else {
                <p class="sync-dry-summary">{{ summary() }}</p>
                <ul class="sync-dry-list">
                    @for (item of items(); track $index) {
                        <li [attr.data-action]="item.action">
                            <span class="access-badge">{{ actionName(item) }}</span>
                            <span class="sync-dry-path">{{ item.path }}</span>
                            <span class="muted">{{ detail(item) }}</span>
                        </li>
                    } @empty {
                        <li class="muted" i18n>Nothing to change: the target is up to date.</li>
                    }
                </ul>
            }
            @if (next() !== null || running()) {
                <button sheetFooter type="button" class="button" (click)="more()" i18n>Show more</button>
            }
            <span sheetFooter class="spacer"></span>
            <button sheetFooter type="button" class="button primary" (click)="sheet.close()" i18n>Close</button>
        </sfe-sheet>
    `,
})
export class SyncDryRunComponent {
    private readonly api = inject(Api);
    protected readonly sheet = viewChild.required<SheetComponent>('sheet');

    protected readonly job = signal<SyncJobView | null>(null);
    protected readonly items = signal<SyncListItem[]>([]);
    protected readonly next = signal<number | null>(null);
    /** The dry run is still going: its list grows. */
    protected readonly running = signal(false);
    protected readonly summary = signal('');
    protected readonly problem = signal<string | null>(null);
    protected readonly heading = signal('');
    protected readonly subtitle = signal<string | null>(null);
    /** Where the next page starts: the last `next` read (kept while a running list has none yet). */
    private after: number | null = null;
    /** The items of the last page read when it had no `next`: read again from `after` by the next `more`. */
    private unfinished = 0;

    async open(job: SyncJobView): Promise<void> {
        this.job.set(job);
        this.heading.set($localize`Dry run of “${job.name}:job:”`);
        this.items.set([]);
        this.after = null;
        this.unfinished = 0;
        this.problem.set(null);
        this.sheet().open();
        await this.more();
    }

    protected actionName(item: SyncListItem): string {
        return ACTION_NAMES[item.action];
    }

    protected detail(item: SyncListItem): string {
        return itemDetail(item);
    }

    protected async more(): Promise<void> {
        const job = this.job();
        if (!job) return;
        try {
            const page = await this.api.syncDryRun(job.id, this.after);
            // A page that reached the end of a list still growing is read again from its start: it replaces itself.
            const kept = this.items().length - this.unfinished;
            this.items.update((items) => [...items.slice(0, kept), ...page.items]);
            this.running.set(page.ended === null);
            this.next.set(page.next);
            this.unfinished = page.next === null ? page.items.length : 0;
            if (page.next !== null) this.after = page.next;
            this.summary.set(
                page.summary ?? $localize`The dry run is still going: Show more reads what it found since.`,
            );
            this.subtitle.set(page.ended ? $localize`Ended ${formatDate(page.ended)}:date:` : null);
        } catch (error) {
            this.problem.set($localize`Could not read the dry run: ${(error as Error).message}:reason:`);
        }
    }
}
