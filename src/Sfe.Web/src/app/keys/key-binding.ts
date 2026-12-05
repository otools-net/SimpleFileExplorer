/*
 * The keys of the app are declared once, per area, in registries of key bindings (`LISTING_KEYS`, `VIEWER_KEYS`,
 * `PLAYER_KEYS`…): the handlers read their keys from them, and the shortcut sheet lists them, so the two can't differ.
 * See agents/docs/features/command-palette.md.
 */

/** One way of pressing a binding: a key, with the modifiers that must (true) or must not (false) be held. */
export interface KeyChord {
    /** The `KeyboardEvent.key` values that press it, in lower case (`'arrowleft'`, `' '`, `'f2'`, `'?'`). */
    readonly keys: readonly string[];
    /** Ctrl, or ⌘ on a Mac: held (true), not held (false), either (left out). */
    readonly mod?: boolean;
    readonly shift?: boolean;
    readonly alt?: boolean;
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
        held(chord.mod, event.ctrlKey || event.metaKey) &&
        held(chord.shift, event.shiftKey) &&
        held(chord.alt, event.altKey)
    );
}

const held = (wanted: boolean | undefined, down: boolean): boolean => wanted === undefined || wanted === down;
