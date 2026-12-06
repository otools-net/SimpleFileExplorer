import { DestroyRef, inject } from '@angular/core';
import { Api } from '../core/api/api.service';
import { LibraryItem } from '../core/models/models';
import { PlaybackSummary } from '../library/marks/file-mark.models';
import { PlaybackMarks } from '../library/marks/playback-marks.service';
import { PlaybackReports, REPORT_INTERVAL } from '../player/playback/playback-reports';
import { readResumeMode } from '../player/playback/resume-choice';
import { FILE_SOURCE } from './file-source';

/** What a reader tells `ReadingProgress` of where it is. */
export interface ReadPlace {
    /** A PDF's page, or the percentage read of a book. */
    position(): number;
    /** A PDF's pages, or 100 for a book; null while unknown. */
    length(): number | null;
    /** A book's exact place (its EPUB CFI); null for a PDF. */
    place(): string | null;
    /** Positions before this one are the document's start: opening it isn't reading it yet. */
    start: number;
}

/**
 * How far the account reads a PDF or a book (agents/docs/features/watched-and-resume.md), on the same rows as what it
 * plays: where the reader opens it, and the reports of where it is, about every 15 seconds while it moves, at once when
 * the last page is reached, and when the document, the viewer or the page is left. Made in the reader's injection
 * context.
 */
export class ReadingProgress {
    private readonly api = inject(Api);
    private readonly marks = inject(PlaybackMarks);
    private readonly library = inject(FILE_SOURCE).library;
    private reports: PlaybackReports | null = null;
    private timer: ReturnType<typeof setInterval> | undefined;
    private readonly listeners = new AbortController();

    constructor() {
        inject(DestroyRef).onDestroy(() => this.stop());
    }

    /**
     * Where `item` opens, by the account's row: `false` from its start (read to the end, or Resume where I left off
     * set to No in this browser), the row when the account started it, null when the row says nothing (never opened,
     * or not followed): the browser's own place then.
     */
    opening(item: LibraryItem): PlaybackSummary | false | null {
        if (readResumeMode() === 'never') return false;
        if (!this.followed(item)) return null;
        const saved = this.marks.state(item);
        return saved?.finished ? false : saved && saved.position > 0 ? saved : null;
    }

    /** Starts reporting where the reader is in `item`, once it is open; nothing for a document not followed. */
    follow(item: LibraryItem, reader: ReadPlace): void {
        if (this.reports || !this.followed(item)) return;
        const reports = new PlaybackReports(this.api, this.marks, {
            path: item.path,
            position: () => reader.position(),
            length: () => reader.length(),
            wasFinished: this.marks.watched(item),
            document: { start: reader.start, place: () => reader.place() },
        });
        this.reports = reports;
        const signal = this.listeners.signal;
        window.addEventListener('pagehide', () => reports.send(false, true), { signal });
        document.addEventListener(
            'visibilitychange',
            () => document.visibilityState === 'hidden' && reports.send(false, true),
            { signal },
        );
        this.timer = setInterval(() => reports.send(), REPORT_INTERVAL);
    }

    /** The last page (or the end of the book) is reached: it is read, said at once. */
    reachedEnd(): void {
        this.reports?.send(true);
    }

    private followed(item: LibraryItem): boolean {
        return this.library && this.marks.canTrack(item);
    }

    /** The document is left: where it was is sent, whatever happens to the page. */
    private stop(): void {
        clearInterval(this.timer);
        this.listeners.abort();
        this.reports?.send(false, true);
    }
}
