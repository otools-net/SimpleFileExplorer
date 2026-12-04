import { Signal } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { OWNS_KEYS } from './viewer-gestures';
import { ViewerItemKeys } from './viewer-item-keys';
import { runViewerKey, ViewerKeyActions } from './viewer-keys';

/** A player shown in the viewer, which may take a key for itself. */
export interface KeyedPlayer {
    handleKey(event: KeyboardEvent): boolean;
}

/** What the viewer's keys reach (`ViewerComponent`). */
export interface ViewerKeydownHost {
    dialog(): HTMLDialogElement;
    /** The video's or the audio file's player shown, if any. */
    player(): KeyedPlayer | undefined;
    item: Signal<LibraryItem | null>;
    actions: ViewerKeyActions;
    itemKeys: ViewerItemKeys;
    /** The slideshow, which takes Space, Esc and the arrows while it is on. */
    slideshow: KeyedPlayer;
}

/**
 * Who gets a key pressed in the viewer: a view that owns its keys (a text), a focused button or the seek bar, the
 * slideshow, the player, the viewer's own keys (`runViewerKey`), then the listing's keys on the file shown
 * (`ViewerItemKeys`).
 */
export class ViewerKeydown {
    constructor(private readonly host: ViewerKeydownHost) {}

    run(event: KeyboardEvent): void {
        const target = event.target as Element;
        if (target.closest?.(OWNS_KEYS)) {
            // The view's keys are its own (arrows move its cursor); Esc leaves it first (unless it used it), then
            // closes.
            if (event.key === 'Escape' && !event.defaultPrevented) {
                event.preventDefault();
                this.host.dialog().focus();
            }
            return;
        }
        if (target instanceof HTMLMediaElement && event.key === ' ') return;
        // The seek bar and lists handle the arrows themselves.
        if (target.matches?.('input[type="range"], select') && event.key.startsWith('Arrow')) return;
        // While a slideshow plays, Space is its pause, even on a button the viewer focused when it opened (Tags, ⋮);
        // the buttons of its own bar keep Space and Enter.
        if (!target.closest?.('.slideshow') && this.host.slideshow.handleKey(event)) {
            event.preventDefault();
            return;
        }
        // A focused button, link or list handles Space/Enter itself.
        if ((event.key === ' ' || event.key === 'Enter') && target.closest?.('button, a, select')) return;
        const item = this.host.item();
        if (this.host.player()?.handleKey(event) || runViewerKey(event, this.host.actions)) event.preventDefault();
        else if (item && this.host.itemKeys.run(event, item)) event.preventDefault();
    }
}
