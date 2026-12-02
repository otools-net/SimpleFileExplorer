import { MenuEntry } from '../../menus/context-menu';
import { textViewTexts } from './text-texts';

/** The part of a file shown, as the parts menu needs it (bytes). */
export interface PartShown {
    offset: number;
    end: number;
    size: number;
}

/** What the parts menu opens: a part from `offset` (bytes; -1: the end), and the part before the one shown. */
export interface PartMoves {
    open(offset: number): void;
    previous(): void;
}

/**
 * Parts › Start / Earlier / Later / End of a file read in parts (`TextViewComponent`'s "⋯" menu); the first two off
 * at the start of the file, the last two at its end, all of them while a part loads.
 */
export function partsEntry(shown: PartShown | null, loading: boolean, moves: PartMoves): MenuEntry {
    const first = !shown || shown.offset === 0 || loading;
    const last = !shown || shown.end >= shown.size || loading;
    const texts = textViewTexts;
    return {
        id: 'parts',
        label: texts.parts(),
        icon: 'rows',
        title: texts.partsHint(),
        submenu: () => [
            {
                id: 'part-start',
                label: texts.start(),
                icon: 'up',
                title: texts.startHint(),
                disabled: first,
                run: () => moves.open(0),
            },
            {
                id: 'part-previous',
                label: texts.earlier(),
                icon: 'left',
                title: texts.earlierHint(),
                disabled: first,
                run: () => moves.previous(),
            },
            {
                id: 'part-next',
                label: texts.later(),
                icon: 'right',
                title: texts.laterHint(),
                disabled: last,
                run: () => moves.open(shown?.end ?? 0),
            },
            {
                id: 'part-end',
                label: texts.end(),
                icon: 'down',
                title: texts.endHint(),
                disabled: last,
                run: () => moves.open(-1),
            },
        ],
    };
}

/** The toolbar entry that keeps the end of a growing file in view. */
export function followEntry(following: boolean, toggle: () => void): MenuEntry {
    const texts = textViewTexts;
    return {
        id: 'follow',
        label: texts.follow(),
        icon: 'down',
        title: texts.followHint(),
        checked: following,
        run: toggle,
    };
}

/** The toolbar entry that wraps long lines or lets them scroll. */
export function wrapEntry(on: boolean, toggle: () => void): MenuEntry {
    const texts = textViewTexts;
    return { id: 'wrap', label: texts.wrap(), icon: 'wrap', title: texts.wrapHint(), checked: on, run: toggle };
}

/** The toolbar entry that asks for a line number to go to. */
export function goToLineEntry(disabled: boolean, goToLine: () => void): MenuEntry {
    return {
        id: 'goToLine',
        label: textViewTexts.goToLine(),
        icon: 'goto-line',
        shortcut: 'Ctrl+Alt+G',
        title: textViewTexts.goToLineHint(),
        disabled,
        run: goToLine,
    };
}
