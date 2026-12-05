/*
 * The keys of the app are declared once, per area, in registries of key bindings (`LISTING_KEYS`, `VIEWER_KEYS`,
 * `PLAYER_KEYS`…): the handlers read their keys from them, and the shortcut sheet lists them, so the two can't differ.
 * See agents/docs/features/command-palette.md.
 */

/**
 * One way of pressing a binding: a key and its modifiers. Ctrl and Alt must not be held unless the chord says so;
 * Shift may be, unless it says not (it types `?`, and `Z` is `z`).
 */
export interface KeyChord {
    /** The `KeyboardEvent.key` values that press it, in lower case (`'arrowleft'`, `' '`, `'f2'`, `'?'`). */
    readonly keys: readonly string[];
    /** Ctrl, or ⌘ on a Mac: held (true), either (`'any'`); not held when left out. */
    readonly mod?: true | 'any';
    /** Alt (⌥ on a Mac): held (true), either (`'any'`); not held when left out. */
    readonly alt?: true | 'any';
    /** Shift: held (true), not held (false); either when left out. */
    readonly shift?: boolean;
}

/** A key of an area: a chord, or another one that does the same (Backspace or Alt+↑). */
export interface KeyBinding extends KeyChord {
    readonly or?: KeyChord;
    /** How the sheet writes the keys when listing each would be long ("1–5"). */
    readonly shown?: string;
    /** Handled by the browser or a library (CodeMirror), not by SFE's code: listed in the sheet only. */
    readonly listedOnly?: boolean;
}

/** The bindings of one area, by name. */
export type KeyRegistry = Readonly<Record<string, KeyBinding>>;

/** True when `event` presses `binding` (either of its chords). */
export function pressed(event: KeyboardEvent, binding: KeyBinding): boolean {
    return chordPressed(event, binding) || (binding.or !== undefined && chordPressed(event, binding.or));
}

/** True when `key` (a `KeyboardEvent.key` in lower case) is one of the binding's keys, whatever the modifiers. */
export function isKeyOf(key: string, binding: KeyBinding): boolean {
    return binding.keys.includes(key) || (binding.or?.keys.includes(key) ?? false);
}

function chordPressed(event: KeyboardEvent, chord: KeyChord): boolean {
    return (
        chord.keys.includes(event.key.toLowerCase()) &&
        held(chord.mod ?? false, event.ctrlKey || event.metaKey) &&
        held(chord.shift ?? 'any', event.shiftKey) &&
        held(chord.alt ?? false, event.altKey)
    );
}

const held = (wanted: boolean | 'any', down: boolean): boolean => wanted === 'any' || wanted === down;
