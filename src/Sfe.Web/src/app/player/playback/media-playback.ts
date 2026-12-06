import { afterNextRender, computed, DestroyRef, inject, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { LibraryItem } from '../../core/models/models';
import { PlaybackMarks } from '../../library/marks/playback-marks.service';
import { MenuEntry } from '../../menus/context-menu';
import { PlaybackReports, REPORT_INTERVAL } from './playback-reports';
import { readResumeMode, resumeEntry, resumePosition, ResumeMode, writeResumeMode } from './resume-choice';

/** Where a player is in its file, and how it moves (its `SeekSource` or `PlayerSource`). */
export interface PlayedSource {
    /** Where the player is in the file, in seconds. */
    currentTime(): number;
    /** The file's length in seconds; 0 while unknown. */
    length(): number;
    seekTo(seconds: number): void;
}

/**
 * The account's playback in a video or audio player (agents/docs/features/watched-and-resume.md): where the file
 * starts (where it stopped, by the browser's Resume where I left off), the Start over offer, and the reports of where
 * it is: about every 15 seconds while it plays, when it pauses or ends, and when the file, the viewer or the page is
 * left. Made in the player's injection context: it starts after the player's first render and sends its last report
 * before the player stops.
 */
export class MediaPlayback {
    private readonly api = inject(Api);
    private readonly marks = inject(PlaybackMarks);
    private readonly mode = signal<ResumeMode>(readResumeMode());
    private reports: PlaybackReports | null = null;
    private timer: ReturnType<typeof setInterval> | undefined;
    private readonly listeners = new AbortController();

    /**
     * The file followed, set when the player first renders (its inputs are known then; a value read earlier would be
     * the inputs' defaults): null for a file the account can't keep playback for.
     */
    private readonly tracked = signal<LibraryItem | null>(null);
    /** Where the file starts, in seconds: 0 from the beginning. Set with `tracked`, before the player starts. */
    private readonly resumeAt = signal(0);
    readonly from = this.resumeAt.asReadonly();
    private readonly offered = signal(readResumeMode() === 'ask');
    /** The position the Start over offer names, while it shows; null otherwise. */
    readonly offer = computed(() => (this.offered() && this.from() > 0 ? this.from() : null));

    /**
     * @param item The file played, when it is one of the library whose playback the account may keep.
     * @param startAt Where the player was asked to start (a renamed file, a window of its own): it wins over resuming.
     * @param element The element playing; only read once the player is shown.
     */
    constructor(
        private readonly item: () => LibraryItem | null,
        private readonly startAt: () => number,
        private readonly element: () => HTMLMediaElement,
        private readonly source: PlayedSource,
    ) {
        afterNextRender(() => this.start());
        inject(DestroyRef).onDestroy(() => this.stop());
    }

    /** Back to the beginning of the file (the offer's button). */
    startOver(): void {
        this.offered.set(false);
        this.source.seekTo(0);
    }

    dismiss(): void {
        this.offered.set(false);
    }

    /** Resume where I left off ▸, for the player's menu; nothing for a file not followed. */
    menuEntries(): MenuEntry[] {
        if (!this.tracked()) return [];
        return [resumeEntry(this.mode(), (mode) => this.choose(mode))];
    }

    private choose(mode: ResumeMode): void {
        this.mode.set(mode);
        writeResumeMode(mode);
    }

    private start(): void {
        const item = this.item();
        if (!this.marks.canTrack(item)) return;
        this.tracked.set(item);
        if (!this.startAt()) this.resumeAt.set(resumePosition(this.marks.state(item), this.mode()));
        const reports = new PlaybackReports(this.api, this.marks, {
            path: item.path,
            position: () => this.source.currentTime(),
            length: () => this.source.length() || item.duration || null,
            wasFinished: this.marks.watched(item),
        });
        this.reports = reports;
        const element = this.element();
        const signal = this.listeners.signal;
        element.addEventListener('pause', () => !element.ended && reports.send(), { signal });
        element.addEventListener('ended', () => reports.send(true), { signal });
        window.addEventListener('pagehide', () => reports.send(false, true), { signal });
        document.addEventListener(
            'visibilitychange',
            () => document.visibilityState === 'hidden' && reports.send(false, true),
            { signal },
        );
        this.timer = setInterval(() => !element.paused && reports.send(), REPORT_INTERVAL);
        if (element instanceof HTMLAudioElement) this.resumeAudio(element);
    }

    /** An audio player has no `startAt`: the file goes on from where it stopped once its length is known. */
    private resumeAudio(element: HTMLAudioElement): void {
        const from = this.from();
        if (!from) return;
        if (element.readyState >= HTMLMediaElement.HAVE_METADATA) this.source.seekTo(from);
        else
            element.addEventListener('loadedmetadata', () => this.source.seekTo(from), {
                once: true,
                signal: this.listeners.signal,
            });
    }

    /** The file is left: its last position is sent, whatever happens to the page. */
    private stop(): void {
        clearInterval(this.timer);
        this.listeners.abort();
        this.reports?.send(false, true);
    }
}
