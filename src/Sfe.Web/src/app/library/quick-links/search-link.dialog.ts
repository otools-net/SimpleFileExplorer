import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { BusyDirective, whileBusy } from '../../shared/busy.directive';
import { SheetComponent } from '../../shared/sheet.component';
import { registerDialog } from '../dialogs.service';
import { QuickLink, SearchLinkAdd } from '../library.models';
import { QuickLinksService } from './quick-links.service';

/** The longest name of a saved search (the server's `QuickLink.MaxNameLength`). */
export const SEARCH_NAME_LENGTH = 100;

type Mode = { kind: 'save'; search: Omit<SearchLinkAdd, 'name'> } | { kind: 'rename'; link: QuickLink };

/**
 * Asks for the name of a saved search: of a search to save in the quick links (the search box's Save button), or the
 * new name of one saved (its menu's Rename…). The name proposed is selected, so typing replaces it.
 */
@Component({
    selector: 'sfe-search-link-dialog',
    imports: [BusyDirective, SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <sfe-sheet #sheet [heading]="heading()" [subtitle]="subtitle()" variant="search-link-dialog">
            <form id="search-link-form" novalidate (submit)="submit($event)">
                <label class="field">
                    <span class="field-label" i18n>Name</span>
                    <input #input type="text" name="name" autocomplete="off" [attr.maxlength]="maxLength"
                           [value]="name()" (input)="name.set(input.value)">
                    <span class="field-hint" i18n>The quick links show the search under this name.</span>
                </label>
            </form>
            <span sheetFooter class="spacer"></span>
            <button sheetFooter type="button" class="button" title="Close without saving anything (Esc)." i18n-title
                    (click)="sheet.close()" i18n>Cancel</button>
            <button sheetFooter type="submit" form="search-link-form" class="button primary" [sfeBusy]="saving()"
                    [disabled]="saving() || !name().trim()">{{ action() }}</button>
        </sfe-sheet>
    `,
})
export class SearchLinkDialog {
    private readonly links = inject(QuickLinksService);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');
    private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('input');

    protected readonly maxLength = SEARCH_NAME_LENGTH;
    protected readonly mode = signal<Mode | null>(null);
    protected readonly name = signal('');
    protected readonly saving = signal(false);

    protected readonly heading = computed(() =>
        this.mode()?.kind === 'rename'
            ? $localize`:dialog title:Rename the search`
            : $localize`:dialog title:Save this search`,
    );
    protected readonly subtitle = computed(() => {
        const mode = this.mode();
        if (!mode) return null;
        return mode.kind === 'rename' ? (mode.link.query ?? null) : mode.search.query;
    });
    protected readonly action = computed(() =>
        this.mode()?.kind === 'rename' ? $localize`:button:Rename` : $localize`:button:Save`,
    );

    constructor() {
        registerDialog((dialogs) => dialogs.searchLink, this);
    }

    /** Asks the name of `search` before saving it; `name` is the one proposed. */
    save(search: Omit<SearchLinkAdd, 'name'>, name: string): void {
        this.open({ kind: 'save', search }, name);
    }

    /** Asks a new name for the saved search `link`. */
    rename(link: QuickLink): void {
        this.open({ kind: 'rename', link }, link.name);
    }

    protected async submit(event: Event): Promise<void> {
        event.preventDefault();
        const mode = this.mode();
        const name = this.name().trim();
        if (!mode || !name || this.saving()) return;
        const done = await whileBusy(this.saving, () =>
            mode.kind === 'rename'
                ? this.links.rename(mode.link, name)
                : this.links.saveSearch({ ...mode.search, name }),
        );
        if (done) this.sheet().close();
    }

    private open(mode: Mode, name: string): void {
        this.mode.set(mode);
        this.name.set(name.slice(0, SEARCH_NAME_LENGTH));
        this.sheet().open();
        setTimeout(() => {
            const input = this.input().nativeElement;
            input.focus();
            input.select();
        });
    }
}
