import { Injectable, signal } from '@angular/core';

/**
 * The renames and deletions this tab is waiting for (`PlaceFiles`). The change feed can refresh the listing before
 * their answer comes (a watcher saw the change on disk, or another tab's change came first): the file renamed would
 * then leave the listing, and the viewer would take it for gone. `ListingPages.reread` waits for them instead, and
 * the folder is read again when one started while it was being read.
 */
@Injectable({ providedIn: 'root' })
export class OwnWrites {
    /** How many are waiting for their answer. */
    readonly running = signal(0);
    private count = 0;
    private waiting: (() => void)[] = [];

    /** How many were started since the page opened: changed when one started since. */
    started(): number {
        return this.count;
    }

    /** Runs `write`, counted while it waits for its answer. */
    async during<T>(write: () => Promise<T>): Promise<T> {
        this.count++;
        this.running.update((n) => n + 1);
        try {
            return await write();
        } finally {
            this.running.update((n) => n - 1);
            if (this.running() === 0) this.ended();
        }
    }

    /** Runs `then` once none is waiting for its answer: at once when none is. */
    afterAll(then: () => void): void {
        if (this.running() === 0) then();
        else this.waiting.push(then);
    }

    private ended(): void {
        const waiting = this.waiting;
        this.waiting = [];
        waiting.forEach((then) => then());
    }
}
