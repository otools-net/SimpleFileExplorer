/** Where subtitles come from: a WebVTT or SRT text at `url`. */
export interface SubtitleSource {
    url: string;
    type: 'vtt' | 'srt';
}

/** A cue as the file times it, in seconds from the start of the video. */
interface TimedCue {
    start: number;
    end: number;
    text: string;
}

/**
 * The subtitles a video player shows, as cues of a text track of its own on the video element (the browser draws
 * them). A conversion's times start at its offset: the cues are moved by it, and again at each new conversion.
 * Parsing is media-captions' (the W3C WebVTT rules, SRT too), fetched with the first subtitles shown.
 */
export class PlayerSubtitles {
    private track: TextTrack | null = null;
    private cues: TimedCue[] = [];
    private offset = 0;
    /** Counts the subtitles asked: one that arrives after a later one is dropped. */
    private asked = 0;

    constructor(private readonly video: () => HTMLVideoElement) {}

    /** Shows the subtitles of `source`, `offset` seconds into the video being where the element's times start. */
    async show(source: SubtitleSource, offset: number): Promise<boolean> {
        const asked = ++this.asked;
        const cues = await load(source);
        if (asked !== this.asked) return false;
        this.cues = cues ?? [];
        this.offset = offset;
        this.draw();
        return cues !== null;
    }

    hide(): void {
        this.asked++;
        this.cues = [];
        this.draw();
    }

    /** A new conversion starts `offset` seconds into the video: the cues move with it. */
    moveTo(offset: number): void {
        if (offset === this.offset) return;
        this.offset = offset;
        this.draw();
    }

    private draw(): void {
        const track = this.ensureTrack();
        if (!track) return;
        for (const cue of [...(track.cues ?? [])]) track.removeCue(cue);
        for (const cue of this.cues) {
            if (cue.end <= this.offset) continue;
            track.addCue(new VTTCue(Math.max(0, cue.start - this.offset), cue.end - this.offset, cue.text));
        }
        track.mode = this.cues.length ? 'showing' : 'hidden';
    }

    /** The element's track for SFE's subtitles, made the first time (a browser without text tracks has none). */
    private ensureTrack(): TextTrack | null {
        const video = this.video();
        if (!this.track && typeof video.addTextTrack === 'function') this.track = video.addTextTrack('subtitles');
        return this.track;
    }
}

/** The cues of `source`; null when it can't be read. */
async function load(source: SubtitleSource): Promise<TimedCue[] | null> {
    try {
        const response = await fetch(source.url, { credentials: 'same-origin' });
        if (!response.ok) return null;
        const text = await response.text();
        const { parseText } = await import('media-captions');
        const { cues } = await parseText(text, { type: source.type });
        return cues.map((cue) => ({ start: cue.startTime, end: cue.endTime, text: cue.text }));
    } catch {
        return null;
    }
}
