import { inject } from '@angular/core';
import { parentPath } from '../../core/paths';
import { ToastAction } from '../../core/feedback/toast.service';
import { UndoHistory } from '../../core/feedback/undo-history';
import { FileJobItem, FileJobView } from '../file.models';
import { jobPlaces, TransferPlaces } from './place-transfers';
import { MadeUndo } from '../undo/undo-made';
import { copiedHint } from '../undo/undo-texts';

/**
 * The Undo of the moves and copies `FileTransfers` started in this tab, kept in the tab's undo history. Made in its
 * injection context.
 */
export class TransferUndo {
    private readonly undos = inject(UndoHistory);
    private readonly made = inject(MadeUndo);

    /** @param moveBack starts the move of `paths` into the folder `target`, between `places`. */
    constructor(
        private readonly moveBack: (paths: string[], target: string, places: TransferPlaces) => Promise<void>,
    ) {}

    /**
     * The Undo of a move or copy this tab started (kept in the tab's undo history): a move goes back, copies in the
     * library go to the trash. Null when it can't be undone (nothing left to undo, copies to another place).
     */
    actionOf(job: FileJobView, undoable: FileJobItem[], done: string): ToastAction | null {
        if (!undoable.length) return null;
        const places = jobPlaces(job);
        if (job.kind === 'move')
            return this.undos.add({
                done,
                hint: $localize`Move them back where they were.`,
                run: () => this.undoMove(undoable, places),
            });
        if (job.kind !== 'copy' || places.to !== null || !this.made.possible()) return null;
        const copies = undoable.map((result) => result.newPath).filter((path): path is string => !!path);
        const since = job.finished ?? new Date().toISOString();
        return this.undos.add({ done, hint: copiedHint(), run: () => this.made.trash(copies, since) });
    }

    /** Undo of a move: the items go back into the folders they came from (in the place they came from). */
    private async undoMove(done: FileJobItem[], { from, to }: TransferPlaces): Promise<void> {
        for (const [origin, paths] of groupByOrigin(done)) await this.moveBack(paths, origin, { from: to, to: from });
    }
}

/**
 * The moves `done` undone: each item back into the folder it came from (one job per folder), asking about names taken
 * there.
 */
function groupByOrigin(done: FileJobItem[]): Map<string, string[]> {
    const groups = new Map<string, string[]>();
    for (const result of done) {
        if (!result.newPath) continue;
        const origin = parentPath(result.path);
        groups.set(origin, [...(groups.get(origin) ?? []), result.newPath]);
    }
    return groups;
}
