import { normalize, searchWords } from '../../admin/admin-search';
import { PALETTE_LIMITS, PaletteItem } from './palette-item';

/**
 * The lines matching `query` (every word in the label or the detail, any case, accents ignored), those whose label
 * holds every word first, each kind cut to its limit and in the palette's order. An empty query keeps every line.
 */
export function matchItems(items: readonly PaletteItem[], query: string): PaletteItem[] {
    const words = searchWords(query);
    const titled: PaletteItem[] = [];
    const others: PaletteItem[] = [];
    for (const item of items) {
        const label = normalize(item.label);
        if (words.every((word) => label.includes(word))) titled.push(item);
        else if (words.every((word) => normalize(`${item.label}\n${item.detail ?? ''}`).includes(word)))
            others.push(item);
    }
    return capped([...titled, ...others]);
}

const ORDER = Object.keys(PALETTE_LIMITS) as (keyof typeof PALETTE_LIMITS)[];

function capped(items: readonly PaletteItem[]): PaletteItem[] {
    return ORDER.flatMap((kind) => items.filter((item) => item.kind === kind).slice(0, PALETTE_LIMITS[kind]));
}
