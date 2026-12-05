import { KeyBinding, pressed } from '../../keys/key-binding';
import { VIEWER_KEYS } from './viewer-key-bindings';

/** What the viewer's keys do. */
export interface ViewerKeyActions {
    zoomed(): boolean;
    zoomable(): boolean;
    zoomOut(): void;
    /** The actual size, or back to fitting the screen. */
    toggleZoom(): void;
    go(step: -1 | 1): void;
    /** A video is playing (W moves it to a window of its own). */
    playing(): boolean;
    popOut(): void;
    /** A file is shown (T opens its tags). */
    showing(): boolean;
    openTags(): void;
    editable(): boolean;
    edit(): void;
    /** P: starts the slideshow (it stops it itself while it is on). */
    toggleSlideshow(): void;
}

/**
 * Runs the viewer's shortcut for `event` (`VIEWER_KEYS`): Esc fits a zoomed picture back (the next Esc closes), Z
 * zooms, the arrows step through the files, W pops a video out, T opens the tags, E the picture editor, P starts the
 * slideshow (H and 0 to 5, the favourite and the rating, are `FileMarks.runKey`, after the player's keys). Returns
 * false when the key isn't one of them (or does nothing now).
 */
export function runViewerKey(event: KeyboardEvent, actions: ViewerKeyActions): boolean {
    const is = (binding: KeyBinding): boolean => pressed(event, binding);
    if (is(VIEWER_KEYS.close) && actions.zoomed()) actions.zoomOut();
    else if (is(VIEWER_KEYS.zoom) && (actions.zoomed() || actions.zoomable())) actions.toggleZoom();
    else if (is(VIEWER_KEYS.previous)) actions.go(-1);
    else if (is(VIEWER_KEYS.next)) actions.go(1);
    else if (is(VIEWER_KEYS.popOut) && actions.playing()) actions.popOut();
    else if (is(VIEWER_KEYS.tags) && actions.showing()) actions.openTags();
    else if (is(VIEWER_KEYS.edit) && actions.editable()) actions.edit();
    else if (is(VIEWER_KEYS.slideshow) && actions.showing()) actions.toggleSlideshow();
    else return false;
    return true;
}
