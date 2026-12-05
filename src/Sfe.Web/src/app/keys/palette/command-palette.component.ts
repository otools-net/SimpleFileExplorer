import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    ElementRef,
    inject,
    signal,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { IconComponent } from '../../shared/icon.component';
import { pressed } from '../key-binding';
import { isMac, Shortcuts } from '../shortcuts.service';
import { PaletteActions } from './palette-actions';
import { PaletteItem } from './palette-item';
import { PALETTE_KEYS } from './palette-key-bindings';
import { matchItems } from './palette-match';
import { PalettePlaces } from './palette-places';

/**
 * The command palette (Ctrl+K, ⌘K on a Mac, or Command palette in the ⋮ menu): one box finding folders (quick links,
 * recent folders, folders of the index), the actions allowed here, the administration's pages, and a search of the
 * words typed. Arrows move, Enter runs, Esc closes; a click runs a line. Made when it opens, removed when it closes
 * (`Shortcuts.palette`). See agents/docs/features/command-palette.md.
 */
@Component({
    selector: 'sfe-command-palette',
    imports: [IconComponent],
    providers: [PalettePlaces, PaletteActions],
    changeDetection: ChangeDetectionStrategy.OnPush,
    // Global classes like every style of the app, but loaded with this component: not in the first download.
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/keys.css',
    templateUrl: './command-palette.component.html',
})
export class CommandPaletteComponent {
    private readonly shortcuts = inject(Shortcuts);
    private readonly places = inject(PalettePlaces);
    private readonly actions = inject(PaletteActions);
    private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
    private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');

    protected readonly query = signal('');
    protected readonly active = signal(0);
    /** The actions of the moment the palette opened (the selection doesn't change while it is open). */
    private readonly pageActions = this.actions.actions();
    protected readonly items = computed(() => {
        const query = this.query();
        const lines = [
            ...this.places.links(),
            ...this.places.recent(),
            ...this.places.found(),
            ...this.pageActions,
            ...this.actions.admin(query),
        ];
        return [...matchItems(lines, query), ...this.places.searchFor(query)];
    });
    protected readonly activeId = computed(() => (this.items().length ? this.lineId(this.active()) : null));
    protected readonly placeholder = $localize`Type a folder's name, an action or a page…`;
    protected readonly shortcut = isMac() ? '⌘K' : 'Ctrl+K';

    constructor() {
        this.places.load();
        afterNextRender(() => {
            this.dialog().nativeElement.showModal();
            this.box().nativeElement.focus();
        });
        inject(DestroyRef).onDestroy(() => this.places.stop());
    }

    protected type(value: string): void {
        this.query.set(value);
        this.active.set(0);
        this.places.lookUp(value);
    }

    /** Arrows move through the lines (round at the ends), Enter runs the line chosen. */
    protected onKey(event: KeyboardEvent): void {
        const count = this.items().length;
        if (pressed(event, PALETTE_KEYS.down) || pressed(event, PALETTE_KEYS.up)) {
            event.preventDefault();
            if (count) this.active.set((this.active() + (pressed(event, PALETTE_KEYS.up) ? -1 : 1) + count) % count);
            this.scrollActive();
        } else if (pressed(event, PALETTE_KEYS.run)) {
            event.preventDefault();
            const item = this.items()[this.active()];
            if (item) this.run(item);
        }
    }

    protected lineId(index: number): string {
        return `palette-line-${index}`;
    }

    protected point(index: number): void {
        this.active.set(index);
    }

    /** Closes the palette first, so that a dialog the line opens comes on top of the page. */
    protected run(item: PaletteItem): void {
        this.dialog().nativeElement.close();
        item.run();
    }

    protected closed(): void {
        this.shortcuts.palette.set(false);
    }

    /** A click on the backdrop (outside the box) closes the palette. */
    protected backdropClick(event: MouseEvent): void {
        if (event.target === this.dialog().nativeElement) this.dialog().nativeElement.close();
    }

    private scrollActive(): void {
        const id = this.activeId();
        if (id) document.getElementById(id)?.scrollIntoView?.({ block: 'nearest' });
    }
}
