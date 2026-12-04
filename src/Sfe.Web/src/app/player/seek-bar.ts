import { formatDuration as formatTime } from '../core/format';

/** What a seek bar plays (`PlayerSource` for a video, which may be the server's conversion from `offset`). */
export interface SeekSource {
    /** The length, in seconds. */
    length(): number;
    /** The position, in seconds. */
    currentTime(): number;
    /** Where the media element's times start, in seconds: the conversion's offset; 0 for a file. */
    playback(): { offset: number };
    /** The position `seconds` can be reached now (a conversion only seeks within what arrived). */
    canSeekTo(seconds: number): boolean;
    seekTo(seconds: number): void;
}

/** The time and picture shown above a point of the bar (`SeekPreview`: a video's frames). */
export interface SeekBarPreview {
    show(fraction: number, duration: number): void;
    hide(): void;
    fractionAt(event: PointerEvent): number;
}

/** What the seek bar of a player needs from it. */
export interface SeekBarHost {
    bar(): HTMLInputElement;
    /** The video or audio element. */
    media(): HTMLMediaElement;
    source: SeekSource;
    preview: SeekBarPreview;
    /** The position and the length, as shown ("1:02 / 3:45"). */
    timeText(text: string): void;
    showControls(): void;
}

/**
 * The seek bar: the position, what is played and buffered, followed while dragged (a conversion that didn't get there
 * yet is asked again once it is released), and the preview of a point while hovered or dragged.
 */
export class SeekBar {
    /** Where the seek bar was released, applied when a drag ends (a converted video asks the server again). */
    private pendingSeek: number | null = null;

    constructor(private readonly host: SeekBarHost) {}

    /** The time and the bar drawn again: the position (unless dragged), what is played and buffered. */
    draw(): void {
        const media = this.host.media();
        const seek = this.host.bar();
        const duration = this.host.source.length();
        const position = this.host.source.currentTime();
        this.host.timeText(`${formatTime(position)} / ${formatTime(duration)}`);
        if (!seek.matches(':active') && this.pendingSeek === null) {
            seek.max = String(duration);
            seek.value = String(position);
        }
        const buffered =
            this.host.source.playback().offset +
            (media.buffered.length ? media.buffered.end(media.buffered.length - 1) : 0);
        seek.style.setProperty('--played', duration ? `${(position / duration) * 100}%` : '0%');
        seek.style.setProperty('--buffered', duration ? `${(buffered / duration) * 100}%` : '0%');
    }

    /** Follows the bar while it is dragged; a conversion that didn't get there yet waits for the release. */
    input(): void {
        const value = Number(this.host.bar().value);
        const duration = this.host.source.length();
        if (this.host.source.canSeekTo(value)) {
            this.pendingSeek = null;
            this.host.media().currentTime = value - this.host.source.playback().offset;
        } else {
            this.pendingSeek = value;
        }
        this.host.preview.show(duration ? value / duration : 0, duration);
        this.host.bar().style.setProperty('--played', duration ? `${(value / duration) * 100}%` : '0%');
        this.host.timeText(`${formatTime(value)} / ${formatTime(duration)}`);
        this.host.showControls();
    }

    /** Hover with a mouse or pen; touch shows the preview while dragging (the input event). */
    hover(event: PointerEvent): void {
        if (event.pointerType !== 'touch')
            this.host.preview.show(this.host.preview.fractionAt(event), this.host.source.length());
    }

    leave(): void {
        if (!this.host.bar().matches(':active')) this.host.preview.hide();
    }

    /** Released: a seek that waited goes there now; the preview stays for a mouse still over the bar. */
    release(event: Event): void {
        if (this.pendingSeek !== null) {
            const target = this.pendingSeek;
            this.pendingSeek = null;
            this.host.source.seekTo(target);
        }
        if ((event as PointerEvent).pointerType !== 'mouse') this.host.preview.hide();
    }
}
