import { not, phrase, Segment, slot, term, text } from './search-segments';

/*
 * The files' descriptions in a search (`desc:beach`, `desc:"by the sea"`, `desc:yes`, `desc:no`), parsed as
 * NoteFilter.TryParse (Sfe.Core/Search/) reads them, and put into words (agents/docs/features/descriptions.md).
 */

const PREFIX = 'desc:';

/** `value`: the text looked for; null for `desc:yes` (`described`) and `desc:no`. */
export type DescClause = {
    kind: 'desc';
    described: boolean;
    value: string | null;
    token: string;
    negated: boolean;
};

/**
 * The clause of a `desc:` term; `ignored` (with a note) when it holds nothing to look for, as the server ignores it,
 * never searched as a word; null for any other term.
 */
export function readDesc(
    body: string,
    token: string,
    negated: boolean,
    notes: Segment[][],
): DescClause | 'ignored' | null {
    if (!body.toLowerCase().startsWith(PREFIX)) return null;
    const value = body.slice(PREFIX.length);
    const typed = value.replaceAll('"', '').trim();
    if (!typed) {
        notes.push(ignoredDescNote(token, negated));
        return 'ignored';
    }
    if (!value.includes('"') && /^(yes|no)$/i.test(typed))
        return { kind: 'desc', described: typed.toLowerCase() === 'yes', value: null, token, negated };
    return { kind: 'desc', described: true, value: typed, token, negated };
}

function ignoredDescNote(token: string, negated: boolean): Segment[] {
    return phrase($localize`${slot('typed')}:typed: is ignored (try ${slot('a')}:a: or ${slot('b')}:b:).`, {
        typed: term(token, 'size', negated),
        a: term('desc:beach', 'text'),
        b: term('desc:yes', 'size'),
    });
}

/** "whose description contains “beach”", "with a description", "NOT with a description". */
export function descPhrase(clause: DescClause): Segment[] {
    if (clause.value !== null)
        return [
            ...not(clause.negated),
            ...phrase($localize`whose description contains ${slot('value')}:value:`, {
                value: term(clause.value, 'text', clause.negated, clause.token),
            }),
        ];
    const described = clause.described !== clause.negated;
    return [text(described ? $localize`with a description` : $localize`without a description`)];
}

/** The notes on description terms: who shares them, and what an excluded text finds. */
export function descNotes(clauses: DescClause[]): Segment[][] {
    const notes: Segment[][] = [];
    if (clauses.length)
        notes.push([text($localize`A file has one description, which is the same for everyone in this space.`)]);
    if (clauses.some((clause) => clause.negated && clause.value !== null))
        notes.push([text($localize`An excluded text also finds the files that have no description.`)]);
    return notes;
}
