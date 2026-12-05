import { Directive, inject, input } from '@angular/core';
import { isMac, Shortcuts } from '../../keys/shortcuts.service';
import { Popovers } from './popovers.service';

/** An entry of the ⋮ menu opening the command palette or the shortcut sheet (`Shortcuts`), the menu closed first. */
@Directive({
    selector: 'button[sfeShortcutEntry]',
    host: { type: 'button', role: 'menuitem', '[title]': 'title()', '(click)': 'open()' },
})
export class ShortcutEntryDirective {
    private readonly shortcuts = inject(Shortcuts);
    private readonly popovers = inject(Popovers);

    readonly sfeShortcutEntry = input.required<'palette' | 'sheet'>();

    protected title(): string {
        return this.sfeShortcutEntry() === 'palette'
            ? $localize`Find a folder, an action or a page of the administration by its name, and open it. \
Shortcut: ${isMac() ? '⌘K' : 'Ctrl+K'}:key:.`
            : $localize`Show the keys that you can use on this page. Shortcut: ?.`;
    }

    protected open(): void {
        this.popovers.close();
        if (this.sfeShortcutEntry() === 'palette') this.shortcuts.openPalette();
        else this.shortcuts.openSheet();
    }
}
