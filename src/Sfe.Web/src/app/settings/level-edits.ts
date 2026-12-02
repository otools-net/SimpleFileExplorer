import type { ControlValue } from './settings-form.service';

/**
 * The changes not saved yet of a level: the controls changed, the locks ticked or unticked, the preset choices set
 * to "Custom…". Kept for a level while another one is shown, then put back over its settings, loaded again.
 */
export interface LevelEdits {
    controls: Record<string, ControlValue>;
    locked: ReadonlySet<string>;
    unlocked: ReadonlySet<string>;
    customPresets: ReadonlySet<string>;
}

/** A level's form as loaded and as it is now (`SettingsForm`). */
export interface LevelForm {
    saved: Record<string, ControlValue>;
    controls: Record<string, ControlValue>;
    savedLocks: ReadonlySet<string>;
    locks: ReadonlySet<string>;
    customPresets: ReadonlySet<string>;
}

/** The changes not saved of a level's form; null when there are none. */
export function editsOf(form: LevelForm): LevelEdits | null {
    const { saved, controls, savedLocks, locks } = form;
    const changed = Object.fromEntries(Object.entries(controls).filter(([key, value]) => value !== saved[key]));
    const locked = new Set([...locks].filter((key) => !savedLocks.has(key)));
    const unlocked = new Set([...savedLocks].filter((key) => !locks.has(key)));
    return Object.keys(changed).length || locked.size || unlocked.size
        ? { controls: changed, locked, unlocked, customPresets: form.customPresets }
        : null;
}

/** `pending` without the kept changes of `level`. */
export function withoutLevel<L, T>(pending: ReadonlyMap<L, T>, level: L): ReadonlyMap<L, T> {
    const next = new Map(pending);
    next.delete(level);
    return next;
}
