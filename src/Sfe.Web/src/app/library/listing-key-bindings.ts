import { KeyRegistry } from '../keys/key-binding';

const ARROWS = ['arrowleft', 'arrowright', 'arrowup', 'arrowdown'];

/**
 * The keys of the listing page (`LibraryPageKeys`, `listing-keys.ts`). Moving and selecting work once a listed item has
 * the focus; none of them work while typing in a field.
 */
export const LISTING_KEYS = {
    move: { keys: ARROWS, mod: false, alt: false, shift: false },
    ends: { keys: ['home', 'end'], mod: false, alt: false, shift: false },
    /** Moving with Shift selects the items passed. */
    extend: { keys: [...ARROWS, 'home', 'end'], mod: false, alt: false, shift: true },
    /** Ctrl+Space too, not ⌘+Space (the Mac's own search): `LibraryPageKeys` refuses ⌘ itself. */
    select: { keys: [' '], alt: false },
    /** The item's link opens it: the browser's own Enter. */
    open: { keys: ['enter'], mod: false, alt: false, listedOnly: true },
    selectAll: { keys: ['a'], mod: true },
    cut: { keys: ['x'], mod: true, shift: false, alt: false },
    copy: { keys: ['c'], mod: true, shift: false, alt: false },
    paste: { keys: ['v'], mod: true, shift: false, alt: false },
    /** Shift+N, or Ctrl+Shift+N where the browser leaves it to the page. */
    newFolder: { keys: ['n'], shift: true, alt: false },
    delete: { keys: ['delete'], mod: false, alt: false, shift: false },
    deleteForGood: { keys: ['delete'], mod: false, alt: false, shift: true },
    /** Alt+Enter, as in Explorer. */
    properties: { keys: ['enter'], mod: false, alt: true, shift: false },
    rename: { keys: ['f2'], mod: false },
    search: { keys: ['/'], mod: false },
    searchHelp: { keys: ['?'], mod: false },
    parent: { keys: ['backspace'], mod: false, or: { keys: ['arrowup'], mod: false, alt: true } },
    previousFolder: { keys: ['['], mod: false },
    nextFolder: { keys: [']'], mod: false },
    /** Closes the top bar's popup, else clears the selection. */
    escape: { keys: ['escape'], mod: false },
} as const satisfies KeyRegistry;
