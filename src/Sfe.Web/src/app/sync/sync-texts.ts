import { formatSize } from '../core/format';
import { icu } from '../core/i18n/icu';
import { SyncAction, SyncJobView, SyncListItem, SyncMode, SyncRunView } from '../core/models/sync.models';

export const MODE_NAMES: Record<SyncMode, string> = {
    copy: $localize`:sync job mode:Copy the changes`,
    mirror: $localize`:sync job mode:Mirror`,
};

export const MODE_HINTS: Record<SyncMode, string> = {
    copy: $localize`New and changed files are copied; nothing is deleted at the target.`,
    mirror: $localize`As copying, and what the source no longer has is deleted at the target (to its trash).`,
};

/** What a dry run's line says the run would do. */
export const ACTION_NAMES: Record<SyncAction, string> = {
    copy: $localize`:sync dry run line:Copy`,
    replace: $localize`:sync dry run line:Replace`,
    adopt: $localize`:sync dry run line:Already there`,
    unchanged: $localize`:sync dry run line:Unchanged`,
    conflict: $localize`:sync dry run line:Changed at the target`,
    delete: $localize`:sync dry run line:Delete`,
};

/** A place's name and the folder in it: "Photos › 2024/Summer", or the place alone for its root. */
export function placeText(placeName: string, path: string | null): string {
    return path ? `${placeName} › ${path}` : placeName;
}

/** The run going on, in a line: "Dry run: 12 copied, 3 replaced… in 2024/Summer". */
export function runText(run: SyncRunView): string {
    const counts = run.counts;
    const done = counts.copied + counts.replaced;
    const parts = [
        run.dryRun
            ? icu($localize`{done, plural, one {# file to write} other {# files to write}}`, { done })
            : icu($localize`{done, plural, one {# file written} other {# files written}}`, { done }),
        icu($localize`{same, plural, one {# already there} other {# already there}}`, {
            same: counts.unchanged + counts.adopted,
        }),
    ];
    if (counts.conflicts + counts.failed > 0)
        parts.push(
            icu($localize`{n, plural, one {# problem} other {# problems}}`, { n: counts.conflicts + counts.failed }),
        );
    if (!run.dryRun && run.bytesDone > 0) parts.push(formatSize(run.bytesDone));
    const text = parts.join(', ');
    const where = run.folder ? $localize`:a sync run's progress:${text}:counts: in ${run.folder}:folder:` : text;
    if (run.cancelling) return $localize`Stopping… ${where}:progress:`;
    return run.dryRun ? $localize`Dry run: ${where}:progress:` : where;
}

/** The last run said whether a mirror's deletes were held: running again past the guards is offered. */
export function deletesHeld(job: SyncJobView): boolean {
    return job.mode === 'mirror' && Boolean(job.lastSummary?.includes('Nothing was deleted'));
}

/** A dry run's line: its size, or a folder's file count. */
export function itemDetail(item: SyncListItem): string {
    if (item.folder)
        return item.files === null
            ? $localize`:a folder in a sync dry run:Folder`
            : icu($localize`{files, plural, one {Folder of # file} other {Folder of # files}}`, { files: item.files });
    return item.size === null ? '' : formatSize(item.size);
}

/** The patterns typed, one per line, without blank lines. */
export function patternsOf(text: string): string[] {
    return text
        .split('\n')
        .map((line) => line.trim())
        .filter((line) => line.length > 0);
}

/** A limit typed: a whole number, or null when empty. */
export function limitOf(text: string): number | null {
    const value = text.trim();
    return value === '' ? null : Number(value);
}
