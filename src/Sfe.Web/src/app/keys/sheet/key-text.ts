import { KeyBinding, KeyChord } from '../key-binding';

/** Names of the keys that aren't written as they are typed. */
const KEY_NAMES: Readonly<Record<string, string>> = {
    ' ': 'Space',
    arrowleft: '←',
    arrowright: '→',
    arrowup: '↑',
    arrowdown: '↓',
    escape: 'Esc',
    enter: 'Enter',
    delete: 'Delete',
    backspace: 'Backspace',
    home: 'Home',
    end: 'End',
    contextmenu: 'Menu',
};

/** How the sheet and the docs write a binding: one text per chord ("Backspace", "Alt+↑"). */
export function chordTexts(binding: KeyBinding, mac: boolean): string[] {
    const first = chordText(binding, mac, binding.shown ?? null);
    return binding.or ? [first, chordText(binding.or, mac, null)] : [first];
}

function chordText(chord: KeyChord, mac: boolean, shown: string | null): string {
    const modifiers = [
        chord.mod === true ? (mac ? '⌘' : 'Ctrl') : null,
        chord.alt === true ? (mac ? '⌥' : 'Alt') : null,
        chord.shift === true ? (mac ? '⇧' : 'Shift') : null,
    ].filter((part): part is string => part !== null);
    const keys = shown ?? chord.keys.map(keyName).join(' / ');
    return [...modifiers, keys].join(mac ? '' : '+');
}

/** A key as written on the keyboard: F2, Esc, ←, A. */
export function keyName(key: string): string {
    return KEY_NAMES[key] ?? (key.length === 1 || /^f\d+$/.test(key) ? key.toUpperCase() : key);
}
