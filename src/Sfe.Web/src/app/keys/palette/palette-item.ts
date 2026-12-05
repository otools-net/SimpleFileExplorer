import { MenuEntry } from '../../menus/menu-target';

/** The kinds of line of the palette, in the order it lists them. */
export type PaletteKind = 'link' | 'recent' | 'found' | 'action' | 'admin' | 'search';

/** A line of the palette: what it opens or runs. */
export interface PaletteItem {
    readonly kind: PaletteKind;
    readonly label: string;
    /** Where it is, or what it acts on, under the label. */
    readonly detail?: string;
    readonly icon: string;
    readonly run: () => void;
}

/** Most lines of each kind listed. */
export const PALETTE_LIMITS: Readonly<Record<PaletteKind, number>> = {
    link: 8,
    recent: 5,
    found: 8,
    action: 12,
    admin: 5,
    search: 1,
};

/**
 * The actions of a menu (the page's, or the selection's) as lines: greyed entries left out, a submenu's entries listed
 * under its name ("Archive › Compress…"), links opening in a new tab run as such; entries with nothing to run skipped.
 */
export function menuActions(entries: readonly MenuEntry[], prefix = ''): PaletteItem[] {
    return entries.flatMap((entry): PaletteItem[] => {
        if (entry.disabled) return [];
        const label = prefix + entry.label;
        if (entry.submenu) return menuActions(entry.submenu(), `${label} › `);
        const run = entry.run ?? (entry.href && entry.newTab ? opener(entry.href) : null);
        return run ? [{ kind: 'action', label, icon: entry.icon, run }] : [];
    });
}

function opener(href: string): () => void {
    return () => window.open(href, '_blank', 'noopener');
}
