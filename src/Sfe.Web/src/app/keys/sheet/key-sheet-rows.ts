import { EDITOR_TOOLS } from '../../editor/edits';
import { chordTexts, keyName } from './key-text';
import { AREA_KEYS, AREA_TITLES } from './key-sheet-texts';
import { SheetArea } from './sheet-areas';

/** A line of the sheet: what a key does, and the keys (several when another chord does the same). */
export interface KeyRow {
    readonly label: string;
    readonly keys: readonly string[];
}

/** A group of the sheet. */
export interface KeyGroup {
    readonly area: SheetArea;
    readonly title: string;
    readonly rows: readonly KeyRow[];
}

/** The groups of `areas`, their keys written for a Mac when `mac`. The editor's tools get a line each. */
export function keyGroups(areas: readonly SheetArea[], mac: boolean): KeyGroup[] {
    return areas.map((area) => ({ area, title: AREA_TITLES[area], rows: areaRows(area, mac) }));
}

function areaRows(area: SheetArea, mac: boolean): KeyRow[] {
    const { keys, labels } = AREA_KEYS[area];
    return Object.entries(keys).flatMap(([name, binding]) =>
        area === 'editor' && name === 'tool'
            ? EDITOR_TOOLS.map((tool) => ({ label: tool.label, keys: [keyName(tool.key.toLowerCase())] }))
            : [{ label: labels[name], keys: chordTexts(binding, mac) }],
    );
}
