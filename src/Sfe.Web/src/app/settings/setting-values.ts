import { SettingLevel, SettingState, SettingsView } from '../core/models/setting.models';
import type { ControlValue } from './settings-form.service';
import { getValue, SettingField } from './settings-schema';
import { SettingChanges } from './settings.models';
import { LevelEdits } from './level-edits';

/** A control's value as the server stores it (a `preset` choice only fills other fields: not called for one). */
export function storedValue(field: SettingField, control: ControlValue): unknown {
    if (field.type === 'checkbox') return Boolean(control);
    if (field.type === 'number' || (field.type === 'select' && field.numeric))
        return String(control).trim() === '' ? NaN : Number(control);
    if (field.type === 'list' || field.type === 'multi-select')
        return String(control)
            .split('\n')
            .map((v) => v.trim())
            .filter(Boolean);
    if (field.type === 'extensions')
        return String(control)
            .split(/[,\s]+/)
            .map((v) => v.trim())
            .filter(Boolean);
    return String(control).trim() || null;
}

/** The changed numbers that are not whole (or empty), checked before asking the server; null when there are none. */
export function invalidNumbers(
    controls: Record<string, ControlValue>,
    fields: ReadonlyMap<string, SettingField>,
): Record<string, string[]> | null {
    const errors: Record<string, string[]> = {};
    for (const [key, control] of Object.entries(controls)) {
        const field = fields.get(key);
        if (field?.type === 'number' && !Number.isInteger(storedValue(field, control)))
            errors[key] = [$localize`Enter a whole number.`];
    }
    return Object.keys(errors).length ? errors : null;
}

/** The controls' values of `settings` by field key: text, or a boolean for check boxes (`preset` choices: none). */
export function controlsOf(
    settings: SettingsView,
    fields: ReadonlyMap<string, SettingField>,
): Record<string, ControlValue> {
    const controls: Record<string, ControlValue> = {};
    for (const [key, field] of fields) {
        if (field.type === 'preset') continue;
        const value = getValue(settings.values, key);
        controls[key] =
            field.type === 'checkbox'
                ? Boolean(value)
                : field.type === 'list' || field.type === 'multi-select'
                  ? ((value as string[] | null) ?? []).join('\n')
                  : field.type === 'extensions'
                    ? ((value as string[] | null) ?? []).join(', ')
                    : value === null || value === undefined
                      ? ''
                      : String(value);
    }
    return controls;
}

/** The settings the level loaded locks for the levels below. */
export function lockedKeys(states: Record<string, SettingState> | null): ReadonlySet<string> {
    return new Set(
        Object.entries(states ?? {})
            .filter(([, state]) => state.locked)
            .map(([key]) => key),
    );
}

/** What a level's changes send: the values as the server stores them, and the locks changed. */
export function changesOf(
    edits: LevelEdits,
    level: SettingLevel,
    fields: ReadonlyMap<string, SettingField>,
): SettingChanges {
    const values = Object.fromEntries(
        Object.entries(edits.controls).flatMap(([key, control]) => {
            const field = fields.get(key);
            return field ? [[key, storedValue(field, control)] as const] : [];
        }),
    );
    return level === 'user' ? { values } : { values, lock: [...edits.locked], unlock: [...edits.unlocked] };
}
