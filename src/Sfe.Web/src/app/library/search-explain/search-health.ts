import { not, phrase, Segment, slot, term } from './search-segments';

/*
 * The library's health in a search (`health:temp`, `health:badext`, `health:broken`, `health:name`), parsed as
 * HealthFilter.TryParse (Sfe.Core/Search/HealthFilter.cs) reads them, and put into words.
 */

/** The checks a `health:` term names, as the server knows them. */
export type HealthCheck = 'temp' | 'badext' | 'broken' | 'name';

/** How a sentence names the files of each check. */
const CHECKS: Record<HealthCheck, () => string> = {
    temp: () => $localize`:files a search finds:temporary or junk files`,
    badext: () => $localize`:files a search finds:files whose content doesn't match their extension`,
    broken: () => $localize`:files a search finds:photos, videos or audio files that a scan couldn't read`,
    name: () => $localize`:files a search finds:files with a name that Windows or other systems refuse`,
};

export interface HealthClause {
    kind: 'health';
    check: HealthCheck;
    token: string;
    negated: boolean;
}

/**
 * The clause of a `health:` term; `ignored` (with a note) when it names no check, as the server ignores it, never
 * searched as a word; null for any other term.
 */
export function readHealth(
    body: string,
    token: string,
    negated: boolean,
    notes: Segment[][],
): HealthClause | 'ignored' | null {
    const lower = body.toLowerCase();
    if (!lower.startsWith('health:')) return null;
    const check = lower.slice(7);
    if (check in CHECKS) return { kind: 'health', check: check as HealthCheck, token, negated };
    notes.push(ignoredHealthNote(token, negated));
    return 'ignored';
}

/** The note saying that a `health:` term naming no check is ignored, with the checks there are. */
function ignoredHealthNote(token: string, negated: boolean): Segment[] {
    return phrase(
        $localize`${slot('typed')}:typed: is ignored (try ${slot('a')}:a:, ${slot('b')}:b:, ${slot('c')}:c: \
or ${slot('d')}:d:).`,
        {
            typed: term(token, 'extension', negated),
            a: term('health:temp', 'extension'),
            b: term('health:broken', 'extension'),
            c: term('health:badext', 'extension'),
            d: term('health:name', 'extension'),
        },
    );
}

/** "that are temporary or junk files", "that are NOT files whose content doesn't match their extension". */
export function healthPhrase(clause: HealthClause): Segment[] {
    const files = term(CHECKS[clause.check](), 'extension', clause.negated, clause.token);
    return phrase($localize`that are ${slot('files')}:files:`, { files: [...not(clause.negated), files] });
}
