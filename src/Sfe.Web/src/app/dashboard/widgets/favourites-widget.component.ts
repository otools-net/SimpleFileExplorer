import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { kindIcon } from '../../core/format';
import { icu } from '../../core/i18n/icu';
import { LibraryItem } from '../../core/models/models';
import { parentPath } from '../../core/paths';
import { routeParams } from '../../library/library-route';
import { ListingStore } from '../../library/listing.store';
import { FAVOURITES_QUERY } from '../../library/marks/file-mark.models';
import { IconComponent } from '../../shared/icon.component';

/** Favourites the card lists; All of them opens the search. */
export const FAVOURITES_SHOWN = 10;

/**
 * The dashboard's Favourites: the account's favourite files (the search `fav:yes`, its first page, by path), each
 * opening in its folder (in the viewer when it has one), and a link to the whole search with how many there are.
 */
@Component({
    selector: 'sfe-favourites-widget',
    imports: [RouterLink, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'favourites-widget' },
    template: `
        <ul class="quick-link-list">
            @for (file of files(); track file.path) {
                <li class="quick-link dashboard-favourite" [attr.data-favourite]="file.path">
                    <a class="quick-link-target" routerLink="/" [queryParams]="folderParams(file)" [title]="hint(file)"
                       (click)="open($event, file)">
                        <svg [sfeIcon]="icon(file)"></svg><span class="quick-link-name">{{ file.name }}</span>
                    </a>
                </li>
            }
        </ul>
        @if (state() === 'failed') {
            <p class="dashboard-card-note" i18n>Your favourites could not be read.</p>
        } @else if (state() === 'ready' && !files().length) {
            <p class="dashboard-card-note" i18n>No favourites yet. To add a file, click the heart on its picture,
            press H in the viewer, or choose Add to my favourites in its menu.</p>
        } @else if (total()) {
            <a class="button small dashboard-favourites-all" routerLink="/" [queryParams]="searchParams">{{
                allText()
            }}</a>
        }
    `,
})
export class FavouritesWidgetComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);

    protected readonly files = signal<LibraryItem[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    /** How many favourites the search counted; "+" when it stopped counting. */
    protected readonly total = signal<{ count: number; capped: boolean } | null>(null);
    protected readonly searchParams = routeParams({ c: null, path: '', q: FAVOURITES_QUERY, sort: '', desc: false });

    async ngOnInit(): Promise<void> {
        try {
            const page = await this.api.search({
                q: FAVOURITES_QUERY,
                path: '',
                after: null,
                limit: FAVOURITES_SHOWN,
                sort: 'path',
                desc: false,
            });
            this.files.set(page.items);
            this.total.set(page.total == null ? null : { count: page.total, capped: Boolean(page.totalCapped) });
            this.state.set('ready');
        } catch {
            this.state.set('failed');
        }
    }

    protected allText(): string {
        const total = this.total();
        const count = `${total?.count.toLocaleString()}${total?.capped ? '+' : ''}`;
        return icu($localize`{total, plural, one {See it in the library} other {See all {count} in the library}}`, {
            total: total?.count ?? 0,
            count,
        });
    }

    protected folderParams(file: LibraryItem) {
        return this.store.libraryParams(parentPath(file.path));
    }

    protected icon(file: LibraryItem): string {
        return kindIcon[file.kind];
    }

    protected hint(file: LibraryItem): string {
        const where = `/${file.path}`;
        return $localize`Open ${where}:place:.`;
    }

    /** A plain click opens the file in its folder; others (a new tab) follow the folder's link. */
    protected open(event: MouseEvent, file: LibraryItem): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        this.store.reveal(file.path, null, true);
    }
}
