import { inject, Injectable, Injector, signal } from '@angular/core';
import { readPreference } from '../../core/browser/preferences';
import type { PlayQueue } from './play-queue';

/** Where this browser keeps the queue between visits (paths only: queue-storage.ts). */
export const QUEUE_KEY = 'sfe.player.queue';

/**
 * The part of the mini player in the first download (agents/docs/features/mini-player.md): whether it shows, and the
 * way to its queue, whose code (`PlayQueue`, the player, the queue sheet) is a chunk loaded the first time something
 * is queued, or at the start when this browser kept a queue from its last visit.
 */
@Injectable({ providedIn: 'root' })
export class MiniPlayerShell {
    private readonly injector = inject(Injector);

    /** The mini player shows (and its chunk loads): something was queued, here or in the last visit. */
    readonly shown = signal(readPreference(QUEUE_KEY) !== null);
    /** A track is in the player: the menus offer "Play after the current track". */
    readonly playing = signal(false);

    /** The queue, loaded with its chunk the first time. */
    async queue(): Promise<PlayQueue> {
        const { PlayQueue } = await import('./play-queue');
        this.shown.set(true);
        return this.injector.get(PlayQueue);
    }

    /** Runs `action` on the queue once its chunk is loaded. */
    run(action: (queue: PlayQueue) => unknown): void {
        void this.queue().then(action);
    }
}
