import { Right, Rights, SETTINGS_RIGHTS } from '../core/rights';

export interface AdminSubpage {
    id: string;
    title: string;
    /** Under its title, instead of the section's description; a section with a single sub-page shows its own. */
    description?: string;
    /** The id of the tab of settings-schema.ts it shows. */
    settings?: string;
    /** Rights, one of which shows it. */
    rights: readonly Right[];
    /** Other words the administration's search finds it by (abbreviations, other names), never shown. */
    words?: string;
}

/** The groups of sections in the sidebar, by key (the key makes the overview's anchors: never translated). */
export const ADMIN_GROUP_TITLES = {
    account: $localize`:administration group:Account`,
    viewing: $localize`:administration group:Viewing`,
    library: $localize`:administration group:Library`,
    media: $localize`:administration group:Media`,
    access: $localize`:administration group:Access`,
    server: $localize`:administration group:Server`,
} as const;

export type AdminGroup = keyof typeof ADMIN_GROUP_TITLES;

export interface AdminSection {
    id: string;
    group: AdminGroup;
    title: string;
    icon: string;
    description: string;
    /** The first one opens by default; with a single one, nothing is listed under the section. */
    subpages: AdminSubpage[];
}

/** The settings of a tab: those with its section's right in the library, and server administrators. */
export const settingsPage = (
    settings: string,
    description?: string,
    title = $localize`:administration page:Settings`,
    id = 'settings',
): AdminSubpage => ({
    id,
    title,
    description,
    settings,
    rights: [SETTINGS_RIGHTS[settings], Rights.serverSettings],
});
/** A sub-page of the section's tools, shown to those with one of `rights`. */
export const page = (id: string, title: string, description: string, ...rights: Right[]): AdminSubpage => ({
    id,
    title,
    description,
    rights,
});
