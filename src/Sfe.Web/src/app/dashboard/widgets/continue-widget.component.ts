import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { formatDuration, kindIcon } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { parentPath } from '../../core/paths';
import { ListingStore } from '../../library/listing.store';
import { readDocument } from '../../library/marks/read-documents';
import { IconComponent } from '../../shared/icon.component';

/** Files the card lists. */
export const CONTINUE_SHOWN = 12;

/**
 * The dashboard's Continue: the videos, audio files, PDFs and books the account started and didn't finish, the latest
 * first (`GET me/playback/continue`, agents/docs/features/watched-and-resume.md). Each opens in its folder, in the
 * viewer, which goes on from where it stopped.
 */
@Component({
    selector: 'sfe-continue-widget',
    imports: [RouterLink, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'continue-widget' },
    template: `
        <ul class="quick-link-list">
            @for (file of files(); track file.path) {
                <li class="quick-link dashboard-continue" [attr.data-continue]="file.path">
                    <a class="quick-link-target" routerLink="/" [queryParams]="folderParams(file)" [title]="hint(file)"
                       (click)="open($event, file)">
                        <svg [sfeIcon]="icon(file)"></svg><span class="quick-link-name">{{ file.name }}</span>
                    </a>
                    <span class="dashboard-card-note">{{ where(file) }}</span>
                    <span class="continue-bar" aria-hidden="true"
                        ><span [style.width.%]="share(file) * 100"></span
                    ></span>
                </li>
            }
        </ul>
        @if (state() === 'failed') {
            <p class="dashboard-card-note" i18n>The files you started could not be read.</p>
        } @else if (state() === 'ready' && !files().length) {
            <p class="dashboard-card-note" i18n>Nothing to continue. When you stop a video, a song, a PDF, a book or a
            comic before its end, it shows here.</p>
        }
    `,
})
export class ContinueWidgetComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);

    protected readonly files = signal<LibraryItem[]>([]);
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');

    async ngOnInit(): Promise<void> {
        try {
            this.files.set((await this.api.continueList(CONTINUE_SHOWN)).items);
            this.state.set('ready');
        } catch {
            this.state.set('failed');
        }
    }

    protected folderParams(file: LibraryItem) {
        return this.store.libraryParams(parentPath(file.path));
    }

    protected icon(file: LibraryItem): string {
        return kindIcon[file.kind];
    }

    /** The share done, 0 to 1. */
    protected share(file: LibraryItem): number {
        const playback = file.playback;
        const length = playback?.duration ?? file.duration;
        return playback && length ? Math.min(1, playback.position / length) : 0;
    }

    /** "Page 12 of 300", "37 %", "12:40 of 45:00". */
    protected where(file: LibraryItem): string {
        const playback = file.playback;
        if (!playback) return '';
        const document = readDocument(file);
        const length = playback.duration ?? file.duration;
        if ((document === 'pdf' || document === 'comic') && length)
            return $localize`Page ${Math.round(playback.position)}:page: of ${length}:pages:`;
        if (document) return $localize`${Math.round(playback.position)}:percent: % read`;
        const at = formatDuration(playback.position);
        return length ? $localize`${at}:time: of ${formatDuration(length)}:length:` : at;
    }

    protected hint(file: LibraryItem): string {
        const where = `/${file.path}`;
        return $localize`Go on with ${where}:place: from where you stopped.`;
    }

    /** A plain click opens the file in its folder's viewer; others (a new tab) follow the folder's link. */
    protected open(event: MouseEvent, file: LibraryItem): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        this.store.reveal(file.path, null, true);
    }
}
