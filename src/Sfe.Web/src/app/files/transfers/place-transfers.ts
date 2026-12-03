import { inject, Injectable } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { PlaceTransferItem } from '../../core/models/connection.models';
import { baseName, parentPath } from '../../core/paths';
import { AccessQuestion, PlaceConflict, PlaceFiles } from '../../core/place-files';
import { ToastService } from '../../core/feedback/toast.service';
import { UsableConnections } from '../../core/usable-connections';
import { Dialogs } from '../../library/dialogs.service';
import { currentPosition } from '../../library/items/listing-position';
import { ListingStore } from '../../library/listing.store';
import { FileJobKind, FileJobView, TransferRequest } from '../file.models';
import { couldNotStart, notDoneToast, takenToast, transferredToast, whereOf } from './operations-texts';

/** The places of a move or copy: a connection's id, null for the library. */
export interface TransferPlaces {
    from: number | null;
    to: number | null;
}

/** The places of a job: those of a transfer between two, else the library's. */
export function jobPlaces(job: FileJobView): TransferPlaces {
    return { from: job.fromConnection ?? null, to: job.toConnection ?? null };
}

/** An ended transfer between places with failed items (skipped ones aside): `api/files/jobs/{id}/retry` takes it. */
export function canRetryTransfer(job: FileJobView): boolean {
    const { from, to } = jobPlaces(job);
    return (
        (from !== null || to !== null) &&
        (job.state === 'completed' || job.state === 'cancelled') &&
        job.results.some((result) => result.status !== 'done' && result.status !== 'skipped')
    );
}

/** A move or copy on `connection`; `keepAccess`: the answer to the keep-access question, once asked. */
interface PlaceMove {
    kind: 'move' | 'copy';
    paths: string[];
    target: string;
    conflict: PlaceConflict;
    connection: number;
    keepAccess?: boolean;
}

/**
 * Moves and copies on a connection (agents/docs/features/connections.md): its provider does them at once, so there is
 * no job and no tags to ask about. Names taken in the target are asked about (keep both, replace) and asked again; a
 * move letting more people see or change a folder is asked about as in the library (the transfer dialog, then
 * `answer`), its folder rules following it on the server. Between two places (a connection and the library, or two
 * connections) a transfer job does them (`between`), followed by `FileTransfers` as a library job; `FileTransfers`
 * asks here first.
 */
@Injectable({ providedIn: 'root' })
export class PlaceTransfers {
    private readonly config = inject(ConfigService);
    private readonly files = inject(PlaceFiles);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);
    private readonly connections = inject(UsableConnections);
    private readonly dialogs = inject(Dialogs);
    /** A move waiting for the answer to the keep-access question (the transfer dialog asks it). */
    private asked: PlaceMove | null = null;

    /** The connection listed, null for the library. */
    here(): number | null {
        return this.config.place()?.id ?? null;
    }

    /** The name of a place: the library's, or the connection's. */
    nameOf(connection: number | null): string {
        return connection === null ? this.config.libraryName() : this.connections.name(connection);
    }

    /** The folders of a job between two places ("Dropbox › Trips", "Library › Photos"); null for one in the library. */
    journey(job: FileJobView): { from: string; to: string } | null {
        const { from, to } = jobPlaces(job);
        if (from === null && to === null) return null;
        const source = job.results[0]?.path ?? job.current;
        return { from: this.folderIn(from, source ? parentPath(source) : ''), to: this.folderIn(to, job.target) };
    }

    /** From the place listed into it. */
    listed(): TransferPlaces {
        return { from: this.here(), to: this.here() };
    }

    /**
     * The transfer job doing a move or copy between two places, or within a connection whose provider can't do it on
     * its side (SFTP's copies); null within one otherwise (its own routes).
     */
    between(kind: FileJobKind, paths: string[], target: string, places: TransferPlaces): TransferRequest | null {
        if (kind !== 'move' && kind !== 'copy') return null;
        if (places.from === places.to && !this.byJob(kind, places.to)) return null;
        return {
            kind,
            from: { connection: places.from, paths },
            to: { connection: places.to, path: target },
            conflicts: 'ask',
        };
    }

    /** A paste or drop within the connection `connection` is done here: false in the library (a job does it there). */
    handles(kind: FileJobKind, paths: string[], target: string, connection = this.here()): boolean {
        if (connection === null) return false;
        if (kind === 'move' || kind === 'copy') void this.run({ kind, paths, target, conflict: 'fail', connection });
        return true;
    }

    /** The keep-access question of a move answered: moved, keeping the access they have now or not. */
    async answer(keepAccess: boolean): Promise<void> {
        const asked = this.asked;
        this.asked = null;
        if (asked) await this.run({ ...asked, keepAccess });
    }

    /**
     * Within the connection listed, its provider can't move (or copy) on its side: the bytes go through the server.
     * Not before it is listed (no name yet): what it can do is not known then.
     */
    private byJob(kind: 'move' | 'copy', connection: number | null): boolean {
        const place = this.config.place();
        if (connection === null || place?.id !== connection || !place.name) return false;
        return kind === 'move' ? !place.serverSideMove : !place.serverSideCopy;
    }

    /** "Dropbox › Trips"; the place's name alone for its root. */
    private folderIn(connection: number | null, folder: string): string {
        const place = this.nameOf(connection);
        return folder ? `${place} › ${baseName(folder)}` : place;
    }

    private async run(move: PlaceMove): Promise<void> {
        const { kind, paths, target, conflict, connection, keepAccess } = move;
        let items: PlaceTransferItem[];
        try {
            items = (await this.files.transfer(kind, paths, target, conflict, { connection, keepAccess })).items;
        } catch (error) {
            if (error instanceof AccessQuestion) this.ask(move, error);
            else this.toasts.error(couldNotStart(kind, (error as Error).message));
            return;
        }
        const where = whereOf(target, this.nameOf(connection));
        const done = items.filter((item) => item.status === 'done');
        const taken = items.filter((item) => item.status === 'exists').map((item) => item.path);
        const failed = items.filter((item) => item.status !== 'done' && item.status !== 'exists');
        if (done.length) {
            this.toasts.success(transferredToast(kind, done.length, where), { timeout: 8000 });
            void this.store.load({ ...currentPosition(), loaded: this.store.items().length + done.length });
        }
        if (taken.length) this.askTaken({ kind, paths: taken, target, connection }, where);
        if (failed.length) this.toasts.error(notDoneToast(kind, failed), 8000);
    }

    /** Who would gain access, asked as the library's moves ask it; `answer` goes on. */
    private ask(move: PlaceMove, question: AccessQuestion): void {
        this.asked = move;
        this.dialogs
            .transfer()
            ?.ask({ kind: 'move', paths: move.paths, target: move.target }, question.gains, move.connection);
    }

    /** Names taken in the target: kept both (a new name) or replaced, as the person chooses, else left. */
    private askTaken(
        taken: { kind: 'move' | 'copy'; paths: string[]; target: string; connection: number },
        where: string,
    ) {
        const { kind, paths, target, connection } = taken;
        this.toasts.show(takenToast(kind, paths, where), {
            timeout: 15000,
            actions: [
                {
                    label: $localize`Keep both`,
                    title: $localize`Keep both. A number is added to the new name.`,
                    run: () => void this.run({ kind, paths, target, conflict: 'keepBoth', connection }),
                },
                {
                    label: $localize`Replace`,
                    title: $localize`Put them in place of those there.`,
                    run: () => void this.run({ kind, paths, target, conflict: 'replace', connection }),
                },
            ],
        });
    }
}
