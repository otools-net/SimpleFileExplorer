import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    signal,
    untracked,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { icu } from '../../core/i18n/icu';
import { IconComponent } from '../../shared/icon.component';
import { ListingStore } from '../listing.store';
import { FolderFilter } from './folder-filter';

/** How long typing pauses before the folder is listed with the text (each pause cancels the request before). */
export const FILTER_PAUSE_MS = 250;

/**
 * The folder filter's box (folder-filter.md), under the location: the listing updates as the user types, "N of M
 * items" tells how many names match, and Esc or the clear button show the whole folder again and close the box. A
 * chunk of its own, with its styles: shown the first time the filter is opened.
 */
@Component({
    selector: 'sfe-folder-filter',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/folder-filter.css',
    host: { class: 'folder-filter', role: 'search' },
    template: `
        <svg sfeIcon="filter" class="folder-filter-icon"></svg>
        <input
            #box
            type="search"
            class="folder-filter-input"
            autocomplete="off"
            spellcheck="false"
            maxlength="255"
            [value]="text()"
            [attr.aria-label]="label"
            [placeholder]="placeholder"
            (input)="typed(box.value)"
            (keydown.escape)="clear($event)"
        />
        <span class="folder-filter-count" aria-live="polite">{{ count() }}</span>
        <button
            type="button"
            class="icon-button small ghost folder-filter-clear"
            [title]="clearTitle"
            [attr.aria-label]="clearLabel"
            (click)="clear()"
        >
            <svg sfeIcon="close"></svg>
        </button>
    `,
})
export class FolderFilterBoxComponent {
    private readonly store = inject(ListingStore);
    protected readonly filter = inject(FolderFilter);
    private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');

    protected readonly label = $localize`Show only the items whose name contains this text`;
    protected readonly placeholder = $localize`Filter by name`;
    protected readonly clearLabel = $localize`Clear the filter`;
    protected readonly clearTitle = $localize`Clear the filter and show the whole folder again (Esc).`;

    /** What is typed; the listing follows it once typing pauses. */
    protected readonly text = signal(this.filter.applied());
    private pause: ReturnType<typeof setTimeout> | undefined;

    /** "12 of 340 items" once the listing shows the matches; nothing before a text is applied. */
    protected readonly count = computed(() => {
        const total = this.store.total();
        if (!this.filter.applied() || this.store.status() !== 'ready' || !total) return '';
        const whole = this.filter.whole();
        return whole === null
            ? icu($localize`{count, plural, one {# item} other {# items}}`, { count: total.count })
            : icu($localize`{whole, plural, one {{shown} of # item} other {{shown} of # items}}`, {
                  whole,
                  shown: total.count,
              });
    });

    constructor() {
        afterNextRender(() => this.focus());
        effect(() => {
            if (this.filter.focusRequests()) untracked(() => this.focus());
        });
        // The folder's whole count, read while it is listed without a text (it changes with the folder).
        effect(() => {
            const total = this.store.total();
            if (!this.filter.applied() && this.store.status() === 'ready' && total)
                untracked(() => this.filter.whole.set(total.count));
        });
        inject(DestroyRef).onDestroy(() => clearTimeout(this.pause));
    }

    protected typed(value: string): void {
        this.text.set(value);
        clearTimeout(this.pause);
        if (!value) this.apply('');
        else this.pause = setTimeout(() => this.apply(value), FILTER_PAUSE_MS);
    }

    /** Esc or the clear button: the whole folder again, and the box closes. */
    protected clear(event?: Event): void {
        event?.preventDefault();
        event?.stopPropagation();
        clearTimeout(this.pause);
        const filtered = this.filter.applied() !== '';
        this.filter.close();
        if (filtered) void this.store.load();
        document.querySelector<HTMLElement>('.folder-filter-button')?.focus();
    }

    private apply(value: string): void {
        if (value === this.filter.applied() || !this.filter.open()) return;
        this.filter.applied.set(value);
        // A new listing: the request of the text before is cancelled, on the server too.
        void this.store.load();
    }

    private focus(): void {
        this.box().nativeElement.focus();
        this.box().nativeElement.select();
    }
}
