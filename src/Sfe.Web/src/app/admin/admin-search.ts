/*
 * The search box of the administration page: finds the sections, sub-pages and settings (settings-schema.ts) of the
 * sections a session sees, and the wizards it may open, by every word typed (any case, accents ignored) in their
 * titles, descriptions, search words, choices and configuration keys. Those whose title holds every word come first.
 */

import { icu } from '../core/i18n/icu';
import { ADMIN_GROUP_TITLES, AdminSection, AdminSubpage } from './admin-sections';
import { SettingField, SettingGroup, TABS } from '../settings/settings-schema';
import type { WizardEntry } from '../wizards/wizard-registry';

export interface AdminSearchResult {
    section: AdminSection;
    subpage: AdminSubpage;
    /** The setting found (its key in settings-schema.ts); none for a section or a sub-page. */
    setting?: string;
    /** The wizard found (its registry id), opened on its own page; `section` is the one it belongs to. */
    wizard?: string;
    title: string;
    /** Where it is: "Section › Sub-page › Group". */
    where: string;
    text?: string;
}

/** The most results listed. */
export const ADMIN_SEARCH_LIMIT = 40;

/** What the results' count says: how many were found, or that only the first ones are shown. */
export function resultsCount(count: number): string {
    return count > ADMIN_SEARCH_LIMIT
        ? icu($localize`The first {limit, number} of {count, number} found: add words to narrow them down.`, {
              limit: ADMIN_SEARCH_LIMIT,
              count,
          })
        : icu($localize`{count, plural, =0 {Nothing found} one {# found} other {# found}}`, { count });
}

/** Lower case without accents, so that "theme" finds "Thème" and the other way round. */
export const normalize = (text: string): string => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

/** The words of a query, normalized. */
export const searchWords = (query: string): string[] => normalize(query).split(/\s+/).filter(Boolean);

/** Everything of a setting a search looks in, besides its title. */
function fieldText(field: SettingField, group: SettingGroup): string[] {
    const choices =
        field.type === 'select'
            ? field.options.map((option) => option[1])
            : field.type === 'preset'
              ? field.presets.map((preset) => preset[0])
              : [];
    return [field.hint, field.help ?? '', field.key, group.title, group.hint ?? '', ...choices];
}

/**
 * Matches of `query` among `sections` (those the session sees) and `wizards` (those it may open), best first; the
 * page lists `ADMIN_SEARCH_LIMIT` of them.
 */
export function searchAdmin(
    query: string,
    sections: AdminSection[],
    wizards: readonly WizardEntry[] = [],
): AdminSearchResult[] {
    const words = searchWords(query);
    if (!words.length) return [];
    const titled: AdminSearchResult[] = [];
    const others: AdminSearchResult[] = [];
    const candidates = [
        ...sections.flatMap(sectionCandidates),
        ...wizardResults(sections, wizards).map((result) => ({ result, more: [result.text ?? '', result.words] })),
    ];
    for (const { result, more } of candidates) {
        const title = normalize(result.title);
        const all = normalize([result.title, result.where, ...more].join('\n'));
        if (words.every((word) => title.includes(word))) titled.push(result);
        else if (words.every((word) => all.includes(word))) others.push(result);
    }
    return [...titled, ...others];
}

/** What a search may find, with the texts it looks in besides the title and the place. */
interface Candidate {
    result: AdminSearchResult;
    more: string[];
}

/** A section, its sub-pages (when it has several) and the settings on them, in this order. */
function sectionCandidates(section: AdminSection): Candidate[] {
    const single = section.subpages.length === 1;
    const found: Candidate[] = [
        {
            result: {
                section,
                subpage: section.subpages[0],
                title: section.title,
                where: ADMIN_GROUP_TITLES[section.group],
                text: section.description,
            },
            more: [section.description],
        },
    ];
    for (const subpage of section.subpages) {
        const where = single ? section.title : `${section.title} › ${subpage.title}`;
        if (!single)
            found.push({
                result: {
                    section,
                    subpage,
                    title: subpage.title,
                    where: section.title,
                    text: subpage.description ?? section.description,
                },
                more: [subpage.words ?? ''],
            });
        found.push(...settingCandidates(section, subpage, where));
    }
    return found;
}

/** The settings of a sub-page's tab, placed at `where` › their group. */
function settingCandidates(section: AdminSection, subpage: AdminSubpage, where: string): Candidate[] {
    const tab = subpage.settings ? TABS.find((t) => t.id === subpage.settings) : undefined;
    return (tab?.groups ?? []).flatMap((group) =>
        group.fields.map((field) => ({
            result: {
                section,
                subpage,
                setting: field.key,
                title: field.label,
                where: `${where} › ${group.title}`,
                text: field.hint,
            },
            more: fieldText(field, group),
        })),
    );
}

/** The wizards as results, under the section each belongs to (none when the session doesn't see it). */
function wizardResults(
    sections: AdminSection[],
    wizards: readonly WizardEntry[],
): (AdminSearchResult & { words: string })[] {
    const where = $localize`:administration search:Wizards`;
    return wizards.flatMap((wizard) => {
        const section = sections.find((candidate) => candidate.id === wizard.home.section);
        const subpage = section?.subpages.find((page) => page.id === wizard.home.page) ?? section?.subpages[0];
        if (!section || !subpage) return [];
        const { id, title, description: text, words } = wizard;
        return [{ section, subpage, wizard: id, title, where, text, words }];
    });
}

/** The address of a result: its wizard's page, or its section and sub-page (none for the section's first one). */
export function resultParams(result: AdminSearchResult): Record<string, string | null> {
    if (result.wizard) return { id: result.wizard };
    return {
        section: result.section.id,
        page: result.subpage.id === result.section.subpages[0].id ? null : result.subpage.id,
    };
}

/** `text` cut into the parts matching one of `words` and the others, to mark the first ones. */
export function markWords(text: string, words: string[]): { text: string; match: boolean }[] {
    // Normalizing keeps the length of the usual letters (é becomes e plus a mark, removed): compare letter by letter.
    const plain = [...text].map((letter) => normalize(letter));
    const matched = new Array<boolean>(plain.length).fill(false);
    const joined = plain.join('');
    // Positions in `joined` back to letters of `text`.
    const letterAt: number[] = [];
    plain.forEach((part, index) => {
        for (let i = 0; i < part.length; i++) letterAt.push(index);
    });
    for (const word of words)
        for (let at = joined.indexOf(word); at >= 0; at = joined.indexOf(word, at + word.length))
            for (let i = at; i < at + word.length; i++) matched[letterAt[i]] = true;
    const parts: { text: string; match: boolean }[] = [];
    [...text].forEach((letter, index) => {
        const last = parts[parts.length - 1];
        if (last && last.match === matched[index]) last.text += letter;
        else parts.push({ text: letter, match: matched[index] });
    });
    return parts;
}
