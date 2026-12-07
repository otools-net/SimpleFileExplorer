import { linkedSignal, untracked } from '@angular/core';
import { VideoStream } from '../core/config.service';
import { StreamProbe } from '../core/models/config.models';

/** What the video element plays: the file, or the conversion from `offset` seconds into the video. */
export interface Playback {
    url: string;
    /** Seconds into the video where the conversion starts (0 for the file). */
    offset: number;
    /** The server's conversion, not the file. */
    streamed: boolean;
}

/** What the source of a player needs from it. */
export interface PlayerSourceHost {
    video(): HTMLVideoElement;
    src(): string;
    stream(): VideoStream | null;
    startAt(): number;
    /** The sound track a conversion plays (from 0; null: the first). */
    audio?(): number | null;
    /** The new source is being waited for. */
    waiting(): void;
    /** The browser can't play the video; `converted`: the server's conversion failed too. */
    unsupported(converted: boolean): void;
    /** The position or the length changed: the time and the bar are drawn again. */
    timeChanged(): void;
    /** Playing was refused (autoplay): the play state is read again. */
    playRefused(): void;
}

/**
 * What a player plays: the file, or the server's conversion of it, played when the browser can't play the file (an
 * error, or no picture), from the start when `stream.always`, or from its button. The conversion has no length and
 * only seeks within what arrived: it starts at `offset` seconds into the video, its times are shifted by it, the
 * length comes from the server, and a seek further away asks for a new conversion from there.
 */
export class PlayerSource {
    /** What the video element plays: the file, or the conversion from `offset` seconds into the video. */
    readonly playback = linkedSignal((): Playback => {
        const stream = this.host.stream();
        return stream?.always
            ? {
                  url: untracked(() => this.streamUrl(stream, this.host.startAt())),
                  offset: this.host.startAt(),
                  streamed: true,
              }
            : { url: this.host.src(), offset: 0, streamed: false };
    });

    private errored = false;
    private started = false;
    /** Length of a converted video, from the server (the conversion has none while it is made). */
    private streamLength: number | null = null;
    /** Waiting for the server to say whether it converts the video. */
    private switching = false;
    /** Play once the new source is loaded (it was playing, or was about to). */
    private resume = false;

    constructor(private readonly host: PlayerSourceHost) {}

    /** The position in the video, in seconds (a conversion's times start at its offset). */
    currentTime(): number {
        return this.playback().offset + this.host.video().currentTime;
    }

    /** The video's length in seconds; 0 while unknown. */
    length(): number {
        const video = this.host.video();
        const own = Number.isFinite(video.duration) ? video.duration : 0;
        const playback = this.playback();
        return playback.streamed ? (this.streamLength ?? playback.offset + own) : own;
    }

    /** A converted video playing from the start asks the server for its length. */
    start(): void {
        const stream = this.host.stream();
        if (this.playback().streamed && stream) void stream.probe().then((probe) => this.setStreamLength(probe));
    }

    /** Goes to `seconds` into the video: within a conversion when it got there, else by asking for one from there. */
    seekTo(seconds: number): void {
        const target = Math.min(Math.max(0, seconds), this.length() || Infinity);
        if (this.canSeekTo(target)) this.host.video().currentTime = target - this.playback().offset;
        else this.restartStream(target);
        this.host.timeChanged();
    }

    /** The file seeks anywhere; a conversion within what the browser can seek in (what arrived). */
    canSeekTo(target: number): boolean {
        const playback = this.playback();
        if (!playback.streamed) return true;
        const local = target - playback.offset;
        const seekable = this.host.video().seekable;
        for (let i = 0; i < seekable.length; i++) {
            if (local >= seekable.start(i) && local <= seekable.end(i)) return true;
        }
        return false;
    }

    /** Plays the server's conversion instead of the file, from where it is (or was to start). */
    async useStream(): Promise<void> {
        const stream = this.host.stream();
        const video = this.host.video();
        if (!stream || this.switching || this.playback().streamed) return;
        this.switching = true;
        const start = this.started || video.currentTime > 0 ? video.currentTime : this.host.startAt();
        const playing = !video.paused || !this.started;
        const probe = await stream.probe();
        this.switching = false;
        if (!probe) {
            this.errored = true;
            this.host.unsupported(true);
            return;
        }
        this.setStreamLength(probe);
        this.started = true;
        this.resume = playing;
        this.playback.set({ url: this.streamUrl(stream, start), offset: start, streamed: true });
    }

    /**
     * Plays the sound track the host now names: a conversion asks again from where it is; the file switches to the
     * conversion (a browser plays the file's own track only).
     */
    changeAudio(): void {
        if (this.playback().streamed) this.restartStream(this.currentTime());
        else void this.useStream();
    }

    /** The file can't be played: the server's conversion takes over when it offers one. */
    failed(): void {
        if (this.errored || this.switching) return;
        if (this.host.stream() && !this.playback().streamed) {
            void this.useStream();
            return;
        }
        this.errored = true;
        this.host.unsupported(this.playback().streamed);
    }

    /**
     * The video's size and length are known: a picture the browser can't decode switches to the conversion (false);
     * else the file starts at `startAt`, and a new source plays on if it was playing.
     */
    loaded(): boolean {
        const playback = this.playback();
        const video = this.host.video();
        // Pictures the browser can't decode (HEVC...) play as a black screen with sound, without an error.
        if (!playback.streamed && !video.videoWidth && this.host.stream()) {
            void this.useStream();
            return false;
        }
        const startAt = this.host.startAt();
        if (!playback.streamed && startAt > 0 && !this.started) {
            this.started = true;
            video.currentTime = Math.min(startAt, video.duration || startAt);
        }
        if (this.resume) {
            this.resume = false;
            video.play().catch(() => this.host.playRefused());
        }
        return true;
    }

    /**
     * The end: a conversion that loops seeks back to its start (the element's own loop would restart at the
     * conversion's offset).
     */
    ended(looping: boolean): void {
        if (!this.playback().streamed || !looping) return;
        this.resume = true;
        this.seekTo(0);
        if (this.canSeekTo(0))
            this.host
                .video()
                .play()
                .catch(() => {});
    }

    /** Asks the server for the conversion from `start` seconds on, playing on if it was playing. */
    private restartStream(start: number): void {
        const stream = this.host.stream();
        if (!stream) return;
        this.resume ||= !this.host.video().paused;
        this.playback.set({ url: this.streamUrl(stream, start), offset: start, streamed: true });
        this.host.waiting();
    }

    /** The conversion from `start`, with the sound track the host names, if it names one. */
    private streamUrl(stream: VideoStream, start: number): string {
        const audio = this.host.audio?.() ?? null;
        return audio === null ? stream.url(start) : stream.url(start, audio);
    }

    private setStreamLength(probe: StreamProbe | null): void {
        this.streamLength = probe?.duration ?? null;
        this.host.timeChanged();
    }
}
