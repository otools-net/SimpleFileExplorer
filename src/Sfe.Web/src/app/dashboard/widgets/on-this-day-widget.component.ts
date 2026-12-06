import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal, ViewEncapsulation } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { icu } from '../../core/i18n/icu';
import { LibraryItem } from '../../core/models/models';
import { parentPath } from '../../core/paths';
import { routeParams } from '../../library/library-route';
import { ListingStore } from '../../library/listing.store';
import { PreviewImageDirective } from '../../library/items/preview-image.directive';
import { PreviewsService } from '../../library/items/previews.service';
import { OnThisDayYear } from '../../library/timeline/timeline.models';

/** Pictures the card shows of each year; the year's search shows them all. */
export const ON_THIS_DAY_SHOWN = 6;

/**
 * The dashboard's On this day (agents/docs/features/timeline.md): the pictures and videos taken on today's month and
 * day in earlier years, grouped by year, newest first. A picture opens in its folder (in the viewer); a year's count
 * opens the search of that day (`taken:`).
 */
@Component({
    selector: 'sfe-on-this-day-widget',
    imports: [RouterLink, PreviewImageDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/on-this-day.css',
    host: { class: 'on-this-day-widget' },
    template: `
        @for (year of rows(); track year.year) {
            <section class="on-this-day-year" [attr.data-year]="year.year">
                <h3 class="on-this-day-heading">
                    <span>{{ year.year }}</span>
                    <a class="dashboard-card-note" routerLink="/" [queryParams]="searchParams(year)"
                       [title]="searchHint(year)">{{ countText(year) }}</a>
                </h3>
                <ul class="on-this-day-pictures">
                    @for (picture of year.shown; track picture.file.path) {
                        <li>
                            <a routerLink="/" [queryParams]="folderParams(picture.file)" [title]="picture.file.name"
                               (click)="open($event, picture.file)">
                                <img [sfePreview]="picture.sources" />
                            </a>
                        </li>
                    }
                </ul>
            </section>
        }
        @if (state() === 'failed') {
            <p class="dashboard-card-note" i18n>The pictures of this day could not be read.</p>
        } @else if (state() === 'ready' && !years().length) {
            <p class="dashboard-card-note" i18n>No pictures or videos were taken on this day in earlier years.</p>
        }
    `,
})
export class OnThisDayWidgetComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly previews = inject(PreviewsService);

    protected readonly years = signal<OnThisDayYear[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    /** Each year with the pictures it shows and their previews' addresses (made once, not at each check). */
    protected readonly rows = computed(() =>
        this.years().map((year) => ({
            ...year,
            shown: year.items
                .slice(0, ON_THIS_DAY_SHOWN)
                .map((file) => ({ file, sources: this.previews.sources(file) })),
        })),
    );

    async ngOnInit(): Promise<void> {
        try {
            this.years.set((await this.api.onThisDay(localDate(new Date()))).years);
            this.state.set('ready');
        } catch {
            this.state.set('failed');
        }
    }

    protected countText(year: OnThisDayYear): string {
        return icu($localize`{count, plural, one {# picture or video} other {# pictures and videos}}`, {
            count: year.count,
        });
    }

    protected searchHint(year: OnThisDayYear): string {
        return $localize`Search for every picture and video taken on this day in ${year.year}:year:.`;
    }

    protected searchParams(year: OnThisDayYear) {
        const day = localDate(new Date()).slice(4);
        return routeParams({ c: null, path: '', q: `taken:${year.year}${day}`, sort: 'taken', desc: false });
    }

    protected folderParams(file: LibraryItem) {
        return this.store.libraryParams(parentPath(file.path));
    }

    /** A plain click opens the file in its folder; others (a new tab) follow the folder's link. */
    protected open(event: MouseEvent, file: LibraryItem): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        this.store.reveal(file.path, null, true);
    }
}

/** The day of `date` on this device's clock, `yyyy-MM-dd`. */
export function localDate(date: Date): string {
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${date.getFullYear()}-${month}-${day}`;
}
