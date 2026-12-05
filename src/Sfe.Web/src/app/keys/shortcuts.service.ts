import { Injectable, signal } from '@angular/core';
import { GLOBAL_KEYS } from './global-keys';
import { pressed } from './key-binding';

/** Where `?` is a character typed: text fields and editors. */
const TYPING =
    'input:not([type="checkbox"]):not([type="radio"]), select, textarea, ' +
    '[contenteditable]:not([contenteditable="false"]), .cm-editor';
/** Where Ctrl+K belongs to an editor (CodeMirror, the picture editor's text). A one-line field leaves it to SFE. */
const EDITING = 'textarea, [contenteditable]:not([contenteditable="false"]), .cm-editor';

/** How long after the start the chunk of the sheet and the palette is fetched. */
const WARM_DELAY_MS = 3000;

/** A Mac, whose palette key is ⌘K (Ctrl+K deletes to the end of the line in its text fields). */
export const isMac = (): boolean => /Mac|iPhone|iPad/.test(navigator.platform || navigator.userAgent);

/**
 * The shortcut sheet (`?`) and the command palette (Ctrl+K, ⌘K on a Mac), both on every page. Their components are
 * loaded only when one opens (`@defer` in `App`). See agents/docs/features/command-palette.md.
 */
@Injectable({ providedIn: 'root' })
export class Shortcuts {
    readonly sheet = signal(false);
    readonly palette = signal(false);
    /**
     * True a few seconds after the start: their chunk is fetched then. A `when` trigger rather than `on idle`, whose
     * code would add 2.5 kB to the first download.
     */
    readonly warm = signal(false);

    constructor() {
        setTimeout(() => this.warm.set(true), WARM_DELAY_MS);
    }

    openSheet(): void {
        this.palette.set(false);
        this.sheet.set(true);
    }

    openPalette(): void {
        this.sheet.set(false);
        this.palette.set(true);
    }

    /** Opens the sheet or the palette for their key; true when it did (the browser's own Ctrl+K is then prevented). */
    run(event: KeyboardEvent): boolean {
        const target = event.target as Element | null;
        if (event.defaultPrevented) return false;
        if (pressed(event, GLOBAL_KEYS.sheet) && !target?.closest?.(TYPING)) this.openSheet();
        else if (this.palettePressed(event) && !target?.closest?.(EDITING)) this.openPalette();
        else return false;
        return true;
    }

    /** Ctrl+K (⌘K on a Mac) while no dialog is open: inside one (the viewer, an editor) the browser keeps it. */
    private palettePressed(event: KeyboardEvent): boolean {
        const platformKey = isMac() ? event.metaKey && !event.ctrlKey : event.ctrlKey && !event.metaKey;
        return pressed(event, GLOBAL_KEYS.palette) && platformKey && !document.querySelector('dialog[open]');
    }
}
