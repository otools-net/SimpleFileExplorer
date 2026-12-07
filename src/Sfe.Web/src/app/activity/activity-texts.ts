import { icu } from '../core/i18n/icu';
import { ActivityLine } from '../core/models/activity.models';

/**
 * The sentences of the activity (agents/docs/features/activity.md): one whole sentence per line, with ICU plurals, so
 * that a translation can put the words in its own order ("Ana added 120 files to Photos/2026.").
 */

/** How a folder is named in a sentence: its path, or the top of the library. */
export function folderName(path: string): string {
    return path || $localize`the top of the library`;
}

/** Who did it: "You", the account's name, someone without an account, or someone (an account deleted since). */
export function whoText(line: ActivityLine): string {
    if (line.mine) return $localize`You`;
    if (line.actor === 'account') return line.name ?? $localize`Someone`;
    return $localize`Someone without an account`;
}

/** The sentence telling `line`. */
export function lineText(line: ActivityLine): string {
    const values = {
        who: whoText(line),
        count: line.count,
        first: line.names[0] ?? '',
        folders: line.folders ? 'yes' : 'no',
        folder: folderName(line.path),
        from: line.from === null ? '' : folderName(line.from),
        detail: line.detail ?? '',
    };
    return icu(message(line), values);
}

function message(line: ActivityLine): string {
    switch (line.kind) {
        case 'added':
            return line.actor === 'none' ? foundMessage() : addedMessage();
        case 'moved':
            return line.from === null ? movedMessage() : movedFromMessage();
        case 'copied':
            return line.from === null ? copiedMessage() : copiedFromMessage();
        case 'renamed':
            return line.count === 1 && line.detail ? renamedOneMessage() : renamedMessage();
        case 'deleted':
            return deletedMessage();
        case 'restored':
            return restoredMessage();
        case 'tagged':
            return taggedMessage();
    }
}

const foundMessage = () =>
    $localize`A scan found {count, plural, =1 {the new file {first}} other {# new files}} in {folder}.`;

const addedMessage = () =>
    $localize`{who} added \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} to {folder}.`;

const movedMessage = () =>
    $localize`{who} moved \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} to {folder}.`;

const movedFromMessage = () =>
    $localize`{who} moved \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} from {from} to {folder}.`;

const copiedMessage = () =>
    $localize`{who} copied \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} to {folder}.`;

const copiedFromMessage = () =>
    $localize`{who} copied \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} from {from} to {folder}.`;

const renamedOneMessage = () => $localize`{who} renamed {detail} to {first} in {folder}.`;

const renamedMessage = () =>
    $localize`{who} renamed \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} in {folder}.`;

const deletedMessage = () =>
    $localize`{who} deleted \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} from {folder}.`;

const restoredMessage = () =>
    $localize`{who} restored \
{count, plural, =1 {{folders, select, yes {the folder {first}} other {{first}}}} \
other {# {folders, select, yes {folders} other {files}}}} from the trash to {folder}.`;

const taggedMessage = () =>
    $localize`{who} gave the tag {detail} to {count, plural, =1 {{first}} other {# files}} in {folder}.`;

/** The kinds the page can show alone, with their names; `''` shows every kind. */
export function kindChoices(): readonly (readonly [string, string])[] {
    return [
        ['', $localize`Everything`],
        ['added,copied', $localize`Added and copied`],
        ['moved,renamed', $localize`Moved and renamed`],
        ['deleted,restored', $localize`Deleted and put back`],
        ['tagged', $localize`Tagged`],
    ];
}
