import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ActivityLineComponent } from '../../activity/activity-line.component';
import { Api } from '../../core/api/api.service';
import { ActivityLine } from '../../core/models/activity.models';

/** Lines the card lists. */
export const RECENTLY_ADDED_SHOWN = 6;

/** The kinds the card shows: new files and copies. */
export const RECENTLY_ADDED_KINDS = 'added,copied';

/**
 * The dashboard's Recently added: the latest lines of the activity that add files (uploads, new files, scans,
 * copies), grouped as the server groups them ("Ana added 120 files to Photos/2026"), each linking to its folder;
 * **Show all** opens the Activity page with the same kinds (agents/docs/features/activity.md).
 */
@Component({
    selector: 'sfe-recently-added-widget',
    imports: [RouterLink, ActivityLineComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'recently-added-widget' },
    styles: '.recently-added-all { display: inline-block; margin-top: 4px; font-size: 13px; }',
    template: `
        @if (lines().length) {
            <ul class="quick-link-list">
                @for (line of lines(); track line.id) {
                    <li><sfe-activity-line [line]="line" [compact]="true" /></li>
                }
            </ul>
            <a class="recently-added-all" routerLink="/activity" [queryParams]="{ kinds: kinds }" i18n>Show all</a>
        }
        @if (state() === 'failed') {
            <p class="dashboard-card-note" i18n>What was added could not be read.</p>
        } @else if (state() === 'ready' && !lines().length) {
            <p class="dashboard-card-note" i18n>Nothing was added yet. When files are uploaded, copied or found by a
            scan in the folders that you can see, they show here.</p>
        }
    `,
})
export class RecentlyAddedWidgetComponent implements OnInit {
    private readonly api = inject(Api);

    protected readonly kinds = RECENTLY_ADDED_KINDS;
    protected readonly lines = signal<ActivityLine[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');

    async ngOnInit(): Promise<void> {
        try {
            const page = await this.api.activity({ kinds: RECENTLY_ADDED_KINDS, limit: RECENTLY_ADDED_SHOWN });
            this.lines.set(page.items);
            this.state.set('ready');
        } catch {
            this.state.set('failed');
        }
    }
}
