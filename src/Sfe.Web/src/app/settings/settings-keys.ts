import { SettingField, SettingGroup, SettingTab, SIMPLE_SETTINGS } from './settings-schema';

/** The fields of `tabs` by key. */
export function fieldsByKey(tabs: readonly SettingTab[]): Map<string, SettingField> {
    return new Map(
        tabs.flatMap((tab) => tab.groups.flatMap((group) => group.fields.map((field) => [field.key, field] as const))),
    );
}

/** Field or group key → the id of the tab holding it. */
export function tabsByKey(tabs: readonly SettingTab[]): Map<string, string> {
    return new Map(
        tabs.flatMap((tab) =>
            tab.groups.flatMap((group) => [
                ...(group.key ? [[group.key, tab.id] as const] : []),
                ...group.fields.map((field) => [field.key, tab.id] as const),
            ]),
        ),
    );
}

/** Field filled by a `preset` choice → that choice. */
export function presetsByFill(fields: ReadonlyMap<string, SettingField>): Map<string, SettingField> {
    return new Map(
        [...fields.values()].flatMap((field) =>
            field.type === 'preset' ? [[field.fills.url, field] as const, [field.fills.name, field] as const] : [],
        ),
    );
}

/** The id of a setting's field on the page (its link target). */
export const settingFieldId = (key: string): string => `setting-${key.replaceAll('.', '-')}`;
/** The group holds one of the most used settings, shown before "Show all". */
export const isSimpleGroup = (group: SettingGroup): boolean =>
    group.fields.some((field) => SIMPLE_SETTINGS.has(field.key));
