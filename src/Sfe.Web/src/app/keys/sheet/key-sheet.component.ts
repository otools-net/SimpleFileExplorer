import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    inject,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { Dialogs } from '../../library/dialogs.service';
import { SheetComponent } from '../../shared/sheet.component';
import { isMac, Shortcuts } from '../shortcuts.service';
import { keyGroups } from './key-sheet-rows';
import { shownAreas } from './sheet-areas';

/**
 * The shortcut sheet (`?`, or Keyboard shortcuts in the ⋮ menu): the keys of what is shown now (the listing, the
 * viewer and its player, an editor), grouped by area, read from the key registries. Made when it opens, removed when
 * it closes (`Shortcuts.sheet`).
 */
@Component({
    selector: 'sfe-key-sheet',
    imports: [SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    // Global classes like every style of the app, but loaded with this component: not in the first download.
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/keys.css',
    templateUrl: './key-sheet.component.html',
})
export class KeySheetComponent {
    private readonly shortcuts = inject(Shortcuts);
    private readonly dialogs = inject(Dialogs);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');

    protected readonly groups = keyGroups(shownAreas(), isMac());
    /** The listing is shown: the search syntax can be opened from here. */
    protected readonly searching = this.groups.some((group) => group.area === 'listing');

    constructor() {
        afterNextRender(() => this.sheet().open());
    }

    protected closed(): void {
        this.shortcuts.sheet.set(false);
    }

    protected openSearchHelp(): void {
        this.sheet().close();
        this.dialogs.searchHelp()?.open();
    }
}
