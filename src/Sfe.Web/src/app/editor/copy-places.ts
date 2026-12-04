import { readPreference, writePreference } from '../core/browser/preferences';
import { MenuEntry } from '../menus/context-menu';
import { EditedCopyPlaces } from './editor.models';

/** Where a copy of an edited picture goes: the folder for edited pictures, or beside the original. */
export type CopyPlace = 'output' | 'beside';

const PLACE_KEY = 'sfe.editor.copyPlace';

/** The place chosen last in this browser (the folder for edited pictures at first). */
export function lastCopyPlace(): CopyPlace {
    return readPreference(PLACE_KEY) === 'beside' ? 'beside' : 'output';
}

export function rememberCopyPlace(place: CopyPlace): void {
    writePreference(PLACE_KEY, place);
}

/**
 * Where Ctrl+S saves a copy without asking: the place chosen last, if this account may write there, else the other
 * one; null when it may write in neither. With one place (or a server that doesn't say), the default.
 */
export function quickCopyPlace(places: EditedCopyPlaces | undefined): CopyPlace | null {
    if (!places?.outputFolder) return places && !places.output && !places.beside ? null : 'output';
    const last = lastCopyPlace();
    const other: CopyPlace = last === 'output' ? 'beside' : 'output';
    return places[last] ? last : places[other] ? other : null;
}

/**
 * The choice that Save a copy offers when there are two places: the one chosen last first, each greyed with its
 * reason when this account may not write there; null with one place (no question).
 */
export function copyChoices(
    places: EditedCopyPlaces | undefined,
    save: (place: CopyPlace) => void,
): MenuEntry[] | null {
    const folder = places?.outputFolder;
    if (!places || !folder) return null;
    const entries: Record<CopyPlace, MenuEntry> = {
        output: {
            id: 'copy-output',
            label: $localize`In “${folder}:folder:”`,
            icon: 'folder',
            title: places.output
                ? $localize`Save the copy in the folder for edited pictures, “${folder}:folder:”.`
                : $localize`You may not add files to “${folder}:folder:”.`,
            disabled: !places.output,
            run: () => save('output'),
        },
        beside: {
            id: 'copy-beside',
            label: $localize`Next to the original`,
            icon: 'file',
            title: places.beside
                ? $localize`Save the copy in the original's folder, with “(edited)” added to its name.`
                : $localize`You may not add files to the original's folder.`,
            disabled: !places.beside,
            run: () => save('beside'),
        },
    };
    return lastCopyPlace() === 'beside' ? [entries.beside, entries.output] : [entries.output, entries.beside];
}
