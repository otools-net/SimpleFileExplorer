import { readPreference, writePreference } from '../core/browser/preferences';

/** How the listing shows its items; `timeline`: the pictures and videos below the folder (or of the search) by date. */
export type View = 'grid' | 'list' | 'single' | 'timeline';
export const VIEWS: readonly View[] = ['grid', 'list', 'single', 'timeline'];
const VIEW_KEY = 'sfe.view';

/** The view this browser keeps (`sfe.view`); the grid when none, or one this version doesn't know. */
export function readView(): View {
    const view = readPreference(VIEW_KEY);
    return VIEWS.includes(view as View) ? (view as View) : 'grid';
}

/** Keeps the view in this browser. */
export function writeView(view: View): void {
    writePreference(VIEW_KEY, view);
}
