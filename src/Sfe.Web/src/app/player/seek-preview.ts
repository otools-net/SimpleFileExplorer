import { formatDuration as formatTime } from '../core/format';
import { TrickplayManifest } from '../core/models/task.models';

/** The elements of the seek bar's preview, and the player (a frame takes at most a third of its width). */
export interface SeekPreviewElements {
    player: HTMLElement;
    bar(): HTMLInputElement;
    preview(): HTMLElement;
    time(): HTMLElement;
    frame(): HTMLElement;
    /** What to name besides the time (the chapter there), if anything. */
    caption?(seconds: number): string | null;
}

/** Where a trickplay frame is: in which sheet, its size on screen, and the sheet's size and offset as CSS values. */
export interface FrameTile {
    sheet: number;
    width: number;
    height: number;
    size: string;
    position: string;
}

/**
 * The trickplay frame of the moment `seconds` into the video, at most 240 pixels wide and a third of `playerWidth`
 * (so it doesn't cover the picture on a phone).
 */
export function frameTile(info: TrickplayManifest, seconds: number, playerWidth: number): FrameTile {
    const frame = Math.min(Math.round(seconds / info.interval), info.count - 1);
    const perSheet = info.columns * info.rows;
    const cell = frame % perSheet;
    const width = Math.round(Math.min(info.tileWidth, 240, playerWidth / 3));
    const height = Math.round((width * info.tileHeight) / info.tileWidth);
    return {
        sheet: Math.floor(frame / perSheet),
        width,
        height,
        size: `${info.columns * width}px ${info.rows * height}px`,
        position: `${-(cell % info.columns) * width}px ${-Math.floor(cell / info.columns) * height}px`,
    };
}

/**
 * The time at a point of the seek bar, shown above it while it is hovered or dragged, with the frame of that moment
 * once the video's trickplay is known.
 */
export class SeekPreview {
    /** Once the video's trickplay is known. */
    private trickplay: {
        info: TrickplayManifest;
        sheetUrl: (index: number) => string;
        sheets: HTMLImageElement[] | null;
    } | null = null;

    constructor(private readonly elements: SeekPreviewElements) {}

    setTrickplay(info: TrickplayManifest | null, sheetUrl: (index: number) => string): void {
        this.trickplay = info && info.count > 0 ? { info, sheetUrl, sheets: null } : null;
    }

    /** Shows the time at `fraction` of the bar (of `duration` seconds) above it, with its frame if any. */
    show(fraction: number, duration: number): void {
        if (!Number.isFinite(duration) || duration <= 0) return;
        fraction = Math.min(Math.max(fraction, 0), 1);
        const seconds = fraction * duration;
        const preview = this.elements.preview();
        const caption = this.elements.caption?.(seconds);
        this.elements.time().textContent = caption ? `${formatTime(seconds)} · ${caption}` : formatTime(seconds);
        preview.classList.toggle('has-frame', Boolean(this.trickplay));
        if (this.trickplay) this.showFrame(seconds);

        // Centred on the position, but kept within the bar.
        const barWidth = this.elements.bar().clientWidth;
        const boxWidth = preview.offsetWidth;
        const left = Math.min(Math.max(fraction * barWidth - boxWidth / 2, 0), Math.max(0, barWidth - boxWidth));
        preview.style.transform = `translateX(${Math.round(left)}px)`;
        preview.classList.add('visible');
    }

    hide(): void {
        this.elements.preview().classList.remove('visible');
    }

    /** Position of the pointer along the bar; the thumb's centre stays half its width inside the ends. */
    fractionAt(event: PointerEvent): number {
        const rect = this.elements.bar().getBoundingClientRect();
        const inset = 7;
        return (event.clientX - rect.left - inset) / Math.max(1, rect.width - 2 * inset);
    }

    private showFrame(seconds: number): void {
        const trickplay = this.trickplay;
        if (!trickplay) return;
        const { info, sheetUrl } = trickplay;
        // Every sheet is requested on the first preview, and the images kept, so moving along the bar doesn't wait.
        trickplay.sheets ??= Array.from({ length: info.sheets }, (_, index) =>
            Object.assign(new Image(), { src: sheetUrl(index) }),
        );
        const tile = frameTile(info, seconds, this.elements.player.clientWidth);
        const style = this.elements.frame().style;
        style.width = `${tile.width}px`;
        style.height = `${tile.height}px`;
        style.backgroundImage = `url("${trickplay.sheets[tile.sheet].src}")`;
        style.backgroundSize = tile.size;
        style.backgroundPosition = tile.position;
    }
}
