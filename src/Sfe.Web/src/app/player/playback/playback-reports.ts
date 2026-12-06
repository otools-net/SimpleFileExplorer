import { Api } from '../../core/api/api.service';
import { PlaybackReport } from '../../library/marks/file-mark.models';
import { PlaybackMarks } from '../../library/marks/playback-marks.service';
import { isRead } from '../../library/marks/read-documents';

/** How often a file playing reports where it is, in milliseconds. */
export const REPORT_INTERVAL = 15_000;

/** What `PlaybackReports` reads from the player. */
export interface ReportedMedia {
    /** The file's path in the library. */
    path: string;
    /** Where the player is, in seconds. */
    position(): number;
    /** The file's length in seconds; null while unknown. */
    length(): number | null;
    /** Played to the end, or marked so, before the player started: it stays so. */
    wasFinished: boolean;
    /**
     * A PDF or a book read (watched-and-resume.md): its position is a page or a percentage, it is read at its last
     * page, and a report that says the same as the last one has the same position and place.
     */
    document?: {
        /** Positions before this one are the document's start: nothing to report. */
        start: number;
        /** A book's exact place (its EPUB CFI). */
        place(): string | null;
    };
}

/**
 * Where a file playing is (or a document read), sent to the server (`PUT me/playback`,
 * agents/docs/features/watched-and-resume.md) and shown on its tile at once. A report that would say the same as the
 * last one is not sent; one sent while the page goes away uses `keepalive`.
 */
export class PlaybackReports {
    private last = -1;
    private lastPlace: string | null = null;

    constructor(
        private readonly api: Api,
        private readonly marks: PlaybackMarks,
        private readonly media: ReportedMedia,
    ) {}

    /** Sends where the player is: `ended` at the end of the file, `leaving` when the page or the file is left. */
    send(ended = false, leaving = false): void {
        const position = this.media.position();
        const document = this.media.document;
        const place = document?.place() ?? null;
        if (!Number.isFinite(position) || (!ended && !this.moved(position, place))) return;
        this.last = position;
        this.lastPlace = place;
        const duration = this.media.length();
        const report: PlaybackReport = { path: this.media.path, position, duration, ended, ...(document && { place }) };
        const finished =
            this.media.wasFinished || ended || (document ? isRead(position, duration) : isFinished(position, duration));
        this.marks.show([{ path: report.path, position, duration, finished, place }]);
        if (leaving) {
            this.api.reportPlaybackOnLeave(report);
            return;
        }
        this.api.reportPlayback(report).then(
            (state) => this.marks.show([state]),
            () => undefined,
        );
    }

    /** Past the start, and somewhere else than the last report said: a second further, another page or place. */
    private moved(position: number, place: string | null): boolean {
        const document = this.media.document;
        if (!document) return position >= 1 && Math.abs(position - this.last) >= 1;
        return position >= document.start && (position !== this.last || place !== this.lastPlace);
    }
}

/**
 * The server's rule (`PlaybackRules.IsFinished`), for what the tile shows before it answers: stopped within the last
 * 30 seconds or the last 5 % (whichever is longer), past the middle.
 */
export function isFinished(position: number, duration: number | null): boolean {
    if (!duration || duration <= 0) return false;
    return duration - position <= Math.max(30, duration * 0.05) && position >= duration / 2;
}
