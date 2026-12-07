import { afterNextRender, computed, DestroyRef, inject, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { Rights } from '../../core/rights';
import { MenuEntry } from '../../menus/context-menu';
import { markerTexts as texts } from './marker-texts';
import { VideoMarker } from './video-tracks.models';

/** What the markers and the A-B loop of a player need from it. */
export interface PlayerMarkersHost {
    /** The video, when it is a file of the library. */
    path(): string | null;
    currentTime(): number;
    seekTo(seconds: number): void;
}

/** A loop shorter than this would only stutter. */
const MIN_LOOP_SECONDS = 0.5;

/**
 * The markers of the video a player shows (agents/docs/features/video-markers.md): the shared ones and the account's
 * own, asked of the server once the player is shown, added and removed from the Markers panel; and the A-B loop,
 * which plays the part between two moments again and again (kept in the player only). Made in the player's injection
 * context.
 */
export class PlayerMarkers {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly aborted = new AbortController();

    readonly texts = texts;
    readonly list = signal<VideoMarker[]>([]);
    /** Whether the Markers panel is open. */
    readonly open = signal(false);
    /** The start (A) and the end (B) of the loop, in seconds; null while not set. */
    readonly loopStart = signal<number | null>(null);
    readonly loopEnd = signal<number | null>(null);
    /** The part played again, once both ends are set in order. */
    readonly loop = computed(() => {
        const [start, end] = [this.loopStart(), this.loopEnd()];
        return start !== null && end !== null && end - start >= MIN_LOOP_SECONDS ? { start, end } : null;
    });

    /** The video is a file of the library, which can have markers: the Markers button is shown. */
    readonly markable = signal(false);
    readonly canAddOwn = computed(() => this.config.can(Rights.playback));
    readonly canShare = computed(() => this.config.can(Rights.shareMarkers));

    constructor(private readonly host: PlayerMarkersHost) {
        afterNextRender(() => void this.load());
        inject(DestroyRef).onDestroy(() => this.aborted.abort());
    }

    toggle(): void {
        this.open.update((open) => !open);
    }

    /** The Markers button, as an entry of the "⋯" menu: it opens the panel. */
    entry(): MenuEntry {
        return {
            id: 'markers',
            label: texts.markers(),
            icon: 'pin',
            title: texts.markersHint(),
            run: () => this.toggle(),
        };
    }

    /** Adds a marker where the video is: the account's own, or one for everyone. */
    async add(label: string, shared: boolean): Promise<void> {
        const path = this.host.path();
        if (!path) return;
        const seconds = Math.round(this.host.currentTime() * 10) / 10;
        try {
            const added = await this.api.addVideoMarker({ path, seconds, label: label.trim() || null, shared });
            this.list.update((list) => [...list, added].sort((a, b) => a.seconds - b.seconds || a.id - b.id));
        } catch (error) {
            this.toasts.error(texts.addFailed((error as Error).message));
        }
    }

    async remove(marker: VideoMarker): Promise<void> {
        try {
            await this.api.removeVideoMarker(marker.id);
            this.list.update((list) => list.filter((m) => m.id !== marker.id));
        } catch (error) {
            this.toasts.error(texts.removeFailed((error as Error).message));
        }
    }

    go(marker: VideoMarker): void {
        this.host.seekTo(marker.seconds);
    }

    /** Sets the loop's start (A) or end (B) where the video is; the other end is kept when it still makes sense. */
    setLoop(end: 'start' | 'end'): void {
        const now = this.host.currentTime();
        if (end === 'start') {
            this.loopStart.set(now);
            if ((this.loopEnd() ?? Infinity) <= now) this.loopEnd.set(null);
        } else {
            this.loopEnd.set(now);
            if ((this.loopStart() ?? -Infinity) >= now) this.loopStart.set(null);
        }
    }

    clearLoop(): void {
        this.loopStart.set(null);
        this.loopEnd.set(null);
    }

    /** The position changed: past the loop's end, the video goes back to its start. */
    timeChanged(seconds: number): void {
        const loop = this.loop();
        if (loop && seconds >= loop.end) this.host.seekTo(loop.start);
    }

    private async load(): Promise<void> {
        const path = this.host.path();
        if (!path || this.config.place()) return;
        this.markable.set(true);
        try {
            this.list.set((await this.api.videoMarkers(path, this.aborted.signal)) ?? []);
        } catch {
            // Not a file the server knows: the panel shows no markers, the loop still works.
        }
    }
}
