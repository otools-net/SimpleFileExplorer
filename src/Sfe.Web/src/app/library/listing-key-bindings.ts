import { KeyRegistry } from '../keys/key-binding';

const ARROWS = ['arrowleft', 'arrowright', 'arrowup', 'arrowdown'];

/**
 * The keys of the listing page (`LibraryPageKeys`, `listing-keys.ts`). Moving and selecting work once a listed item has
 * the focus; none of them work while typing in a field.
 */
export const LISTING_KEYS = {
    move: { keys: ARROWS, shift: false },
    ends: { keys: ['home', 'end'], shift: false },
    /** Moving with Shift selects the items passed. */
    extend: { keys: [...ARROWS, 'home', 'end'], shift: true },
    /** Ctrl+Space too, not ⌘+Space (the Mac's own search): `LibraryPageKeys` refuses ⌘ itself. */
    select: { keys: [' '], mod: 'any' },
    /** The item's link opens it: the browser's own Enter. */
    open: { keys: ['enter'], listedOnly: true },
    selectAll: { keys: ['a'], alt: 'any', mod: true },
    cut: { keys: ['x'], mod: true, shift: false },
    copy: { keys: ['c'], mod: true, shift: false },
    paste: { keys: ['v'], mod: true, shift: false },
    /** Shift+N, or Ctrl+Shift+N where the browser leaves it to the page. */
    newFolder: { keys: ['n'], mod: 'any', shift: true },
    delete: { keys: ['delete'], shift: false },
    deleteForGood: { keys: ['delete'], shift: true },
    /** I, or Alt+Enter as in Explorer: the details panel; on phones, the properties sheet. */
    details: { keys: ['i'], shift: false, or: { keys: ['enter'], alt: true, shift: false } },
    rename: { keys: ['f2'], alt: 'any' },
    search: { keys: ['/'], alt: 'any' },
    /** The folder filter (folder-filter.md): folders only, not searches nor the timeline. */
    filter: { keys: ['f'], shift: false },
    parent: { keys: ['backspace'], alt: 'any', or: { keys: ['arrowup'], alt: true } },
    previousFolder: { keys: ['['], alt: 'any' },
    nextFolder: { keys: [']'], alt: 'any' },
    /** Closes the top bar's popup, else clears the selection. */
    escape: { keys: ['escape'], alt: 'any' },
} as const satisfies KeyRegistry;
