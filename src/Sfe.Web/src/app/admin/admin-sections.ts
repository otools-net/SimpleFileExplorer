/*
 * The sections of the administration page (`admin?section=&page=`), listed in its sidebar under their `group`, each
 * with its sub-pages under it (on phones, as chips). A sub-page with `settings` shows that tab of settings-schema.ts
 * (each tab belongs to exactly one sub-page); the others show the section's tools. A sub-page shows to those with one
 * of its `rights` (/api/config); a section with none of its sub-pages left is not listed. My account comes first:
 * everyone has it. `/admin` without a section is the overview of the sections (on phones, their list).
 */

import { ADMIN_GROUP_TITLES, AdminGroup, AdminSection, AdminSubpage } from './admin-section.models';
import { ACCOUNT_VIEWING_SECTIONS } from './admin-sections-account-viewing';
import { LIBRARY_MEDIA_SECTIONS } from './admin-sections-library-media';
import { ACCESS_SERVER_SECTIONS } from './admin-sections-access-server';

export { ADMIN_GROUP_TITLES } from './admin-section.models';
export type { AdminGroup, AdminSection, AdminSubpage } from './admin-section.models';

/** Every section, in the order of the sidebar (the sections of each group: `admin-sections-<groups>.ts`). */
export const ADMIN_SECTIONS: AdminSection[] = [
    ...ACCOUNT_VIEWING_SECTIONS,
    ...LIBRARY_MEDIA_SECTIONS,
    ...ACCESS_SERVER_SECTIONS,
];

/** Sub-pages that moved, "section/page" to where they are now: old bookmarks still open them. Never remove one. */
export const ADMIN_MOVED: Readonly<Record<string, { section: string; page: string }>> = {
    'system/streams': { section: 'playback', page: 'streams' },
    'playback/settings': { section: 'playback', page: 'player' },
};

/** Where the sub-page of an address that moved is now, if it moved. */
export function movedPage(section: string | null, page: string | null): { section: string; page: string } | undefined {
    return section && page ? ADMIN_MOVED[`${section}/${page}`] : undefined;
}

/** The sections by group, in order, for the sidebar. */
export function groupsOf(sections: AdminSection[]): { id: AdminGroup; title: string; sections: AdminSection[] }[] {
    return [...new Set(sections.map((s) => s.group))].map((id) => ({
        id,
        title: ADMIN_GROUP_TITLES[id],
        sections: sections.filter((s) => s.group === id),
    }));
}

export const ADMIN_GROUPS = groupsOf(ADMIN_SECTIONS);

/** The id of a group's heading on the overview, the breadcrumbs' link to it. */
export const groupId = (group: AdminGroup): string => `admin-group-${group}`;

/** The sections and sub-pages a session sees: those with one of their rights (`canAny`). */
export function visibleSections(canAny: (rights: readonly string[]) => boolean): AdminSection[] {
    return ADMIN_SECTIONS.map((section) => ({
        ...section,
        subpages: section.subpages.filter((page) => canAny(page.rights)),
    })).filter((section) => section.subpages.length > 0);
}

/** The section with `id` among `sections` (all of them by default), the first one otherwise. */
export function findSection(id: string | null, sections: AdminSection[] = ADMIN_SECTIONS): AdminSection {
    return sections.find((section) => section.id === id) ?? sections[0];
}

/** The sub-page of `section` with `id`, its first one otherwise. */
export function findSubpage(section: AdminSection, id: string | null): AdminSubpage {
    return section.subpages.find((page) => page.id === id) ?? section.subpages[0];
}

/** The section and sub-page showing the tab `settings` of settings-schema.ts. */
export function locateSettings(settings: string): { section: AdminSection; subpage: AdminSubpage } | undefined {
    for (const section of ADMIN_SECTIONS) {
        const subpage = section.subpages.find((page) => page.settings === settings);
        if (subpage) return { section, subpage };
    }
    return undefined;
}
