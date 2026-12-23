import { LibraryItem } from '../core/models/models';

/**
 * One entry of a context menu: an action (`run`), a link (`href`; `newTab` opens it in a tab of its own, as a real
 * link so no popup blocker stops it and a middle click works too), or a submenu shown in its place.
 */
export interface MenuEntry {
    id: string;
    label: string;
    icon: string;
    /** Its key, shown at the end of the line. */
    shortcut?: string;
    title: string;
    run?: () => void;
    href?: string;
    newTab?: boolean;
    submenu?: () => MenuEntry[];
    /** An on/off entry (loop, mute): a check mark while on. */
    checked?: boolean;
    /** Shown greyed out and not run (its title says why, under its label on phones), as its button is disabled. */
    disabled?: boolean;
    /** Entries of different groups are kept apart by a line (Open…, the clipboard, Delete…, Properties). */
    group?: string;
}

/** What a menu is about (see agents/docs/development/context-menu-plan.md for which menu shows where). */
export type MenuTargetKind =
    | 'file'
    | 'folder'
    | 'folderLink'
    | 'fileLink'
    | 'tag'
    | 'background'
    | 'page'
    | 'job'
    | 'trash'
    | 'historyEntry'
    | 'appLink'
    | 'overflow';

/**
 * Something with a context menu: it brings its own entries, so the pages, the viewer or the administration add theirs.
 */
export interface MenuTarget {
    kind: MenuTargetKind;
    /** The same key: the same target (its ⋮ button closes the menu it opened). */
    key: string;
    /** The menu's title on phones (a sheet), and its label. */
    name: string;
    entries(): MenuEntry[];
    /** A long press on a touch screen does this instead of opening the menu (listed items: selected). */
    touch?(): void;
    /** The listed item it is about. */
    item?: LibraryItem;
}

/** The open menu: its target, where, what opened it (focus goes back there), and whether a finger did. */
export interface OpenMenu {
    target: MenuTarget;
    x: number;
    y: number;
    trigger: HTMLElement | null;
    /**
     * A button (a ⋮) opened it and closes it again (`ContextMenu.toggle`): a press on it is left to the button. A right
     * click's element (a tile, the viewer's stage) is no such button: a press there closes the menu like anywhere else.
     */
    button?: boolean;
    /** A finger opened it: the focus stays where it is, nothing to move between entries with. */
    touch: boolean;
}
