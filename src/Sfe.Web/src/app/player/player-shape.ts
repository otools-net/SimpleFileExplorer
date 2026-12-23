import { computed, Signal, signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';

/** A video's width and height in pixels, as shown (a phone's upright video: taller than wide). */
export interface VideoShape {
    width: number;
    height: number;
}

/**
 * The shape of the video the player shows (video-player.md): the index's (its rotation applied), else what the browser
 * read the first time it loaded. Kept through later loads (a jump in a conversion asks for a new address, the browser
 * forgets the size until it has read it again), so the box keeps its size instead of shrinking to an empty 320×180.
 * One per player, which shows one file.
 */
export class PlayerShape {
    private readonly read = signal<VideoShape | null>(null);
    /** Null while neither the index nor the browser knows it. */
    readonly size: Signal<VideoShape | null> = computed(() => indexedShape(this.item()) ?? this.read());

    constructor(private readonly item: () => LibraryItem | null) {}

    /** The video's metadata arrived: its size is kept unless one is known already (a conversion may be smaller). */
    loaded(video: HTMLVideoElement): void {
        if (this.read() || !video.videoWidth || !video.videoHeight) return;
        this.read.set({ width: video.videoWidth, height: video.videoHeight });
    }
}

function indexedShape(item: LibraryItem | null): VideoShape | null {
    const { width, height } = item ?? {};
    return width && height && width > 0 && height > 0 ? { width, height } : null;
}
