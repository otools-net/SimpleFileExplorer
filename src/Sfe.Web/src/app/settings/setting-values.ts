import type { ControlValue } from './settings-form.service';
import { SettingField } from './settings-schema';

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
