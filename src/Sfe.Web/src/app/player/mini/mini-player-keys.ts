import { pressed } from '../../keys/key-binding';
import { MINI_PLAYER_KEYS } from './mini-player-key-bindings';

/** What the mini player's keys do. */
export interface MiniKeyActions {
    togglePlay(): void;
    step(by: 1 | -1): void;
    toggleQueue(): void;
    /** Closes the queue; false when it isn't open. */
    closeQueue(): boolean;
}

/** Where a key is the page's own: text typed, or a dialog open (the viewer has its own player keys). */
const OWN_KEYS = 'input, select, textarea, [contenteditable]:not([contenteditable="false"]), .cm-editor';

/** Runs the mini player's key of `event`; true when it was one. */
export function runMiniKey(event: KeyboardEvent, actions: MiniKeyActions): boolean {
    if (event.defaultPrevented || document.querySelector('dialog[open]')) return false;
    if ((event.target as Element | null)?.closest?.(OWN_KEYS)) return false;
    if (pressed(event, MINI_PLAYER_KEYS.playPause)) actions.togglePlay();
    else if (pressed(event, MINI_PLAYER_KEYS.previous)) actions.step(-1);
    else if (pressed(event, MINI_PLAYER_KEYS.next)) actions.step(1);
    else if (pressed(event, MINI_PLAYER_KEYS.queue)) actions.toggleQueue();
    else return pressed(event, MINI_PLAYER_KEYS.closeQueue) && actions.closeQueue();
    return true;
}
