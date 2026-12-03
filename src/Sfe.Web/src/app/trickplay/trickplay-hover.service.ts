import { computed, DestroyRef, effect, inject, Injectable } from '@angular/core';
import { Api } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { TrickplayManifest } from '../core/models/task.models';
import { ListingStore } from '../library/listing.store';
import { CardHover, PlayingPreview } from './card-hover';

const HOVER_FRAME_MS = 250; // 4 frames a second
const HOVER_MAX_FRAMES = 40; // a loop goes through the whole video in at most ~10 s

/** What a hovered (or held) card plays over its preview: the trickplay of a video, an animated image. */
export interface HoverPlayer {
    /** Whether hovering the card now may play anything (settings, the item's kind and preview). */
    enabled(): boolean;
    /** Resolves to whether there is something to play for `path` (asked once the hover delay is up). */
    ready(path: string): Promise<boolean>;
    /** `ready`'s answer when it has come, false before. */
    isReady(path: string): boolean;
    /** Starts playing in `container`; returns what stops it. */
    play(container: HTMLElement, path: string): () => void;
}

/**
 * Plays the existing trickplay of a video over its thumbnail while the mouse rests on its tile or row (touch: while
 * a finger holds it): frames picked evenly along the whole video, looping, with a thin bar showing where they are.
 * Only what exists is shown: hovering doesn't queue a video. One preview plays at a time; the descriptions are kept
 * for the listing (`Trickplay:HoverPreview`, off in the settings). The hover and hold gestures also serve other
 * players (`attach`'s `player`, e.g. animated images), one preview playing at a time among them all.
 */
@Injectable({ providedIn: 'root' })
export class TrickplayHoverService {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);

    /** Path → promise of the description, or of null when there is none. */
    private readonly manifests = new Map<string, Promise<TrickplayManifest | null>>();
    /** Path → the description once answered, for decisions that can't wait. */
    private readonly known = new Map<string, TrickplayManifest | null>();
    /** The playing preview, one among every card. */
    private readonly playing: PlayingPreview = { stop: null };
    private readonly videos: HoverPlayer = {
        enabled: () => this.enabled(),
        ready: async (path) => ((await this.load(path))?.count ?? 0) > 0,
        isReady: (path) => (this.known.get(path)?.count ?? 0) > 0,
        play: (container, path) => {
            // Asked once `isReady` said yes: the manifest is known.
            const info = this.known.get(path);
            return info ? this.play(container, path, info) : () => undefined;
        },
    };

    private readonly enabled = computed(() => {
        const config = this.config.config();
        return Boolean(config?.features.trickplay && config.trickplayHover);
    });

    constructor() {
        // A new listing: videos may have got (new) trickplay since.
        effect(() => {
            this.store.generation();
            this.manifests.clear();
            this.known.clear();
        });
    }

    /**
     * Hovering `card` (the listing's tile or row) plays the trickplay of the video at `path()` in `container()` (its
     * thumbnail's box, positioned). Touch screens have no hover: pressing and holding the card plays it until the
     * finger lifts; a tap still opens the video and a scroll cancels the hold (the browser takes the touch over).
     * Stops listening when `destroyRef` is destroyed. `player`: what plays, the video's trickplay by default.
     */
    attach(
        card: HTMLElement,
        container: () => HTMLElement,
        path: () => string,
        destroyRef: DestroyRef,
        player: HoverPlayer = this.videos,
    ): void {
        const hover = new CardHover(card, { container, path, player }, this.playing);
        hover.listen();
        destroyRef.onDestroy(() => hover.stop());
    }

    private load(path: string): Promise<TrickplayManifest | null> {
        let manifest = this.manifests.get(path);
        if (!manifest) {
            manifest = this.api
                .existingTrickplay(path)
                .catch(() => null)
                .then((info) => {
                    this.known.set(path, info);
                    return info;
                });
            this.manifests.set(path, manifest);
        }
        return manifest;
    }

    private play(container: HTMLElement, path: string, info: TrickplayManifest): () => void {
        const { tileWidth: width, tileHeight: height, columns } = info;
        const perSheet = columns * info.rows;
        const step = Math.max(1, Math.ceil(info.count / HOVER_MAX_FRAMES));
        const urls = this.config.links;
        const sheets = Array.from({ length: info.sheets }, (_, index) =>
            Object.assign(new Image(), { src: urls.trickplaySheet(path, index, info.version) }),
        );
        const canvas = Object.assign(document.createElement('canvas'), { className: 'trickplay-hover', width, height });
        const progress = Object.assign(document.createElement('span'), { className: 'trickplay-hover-progress' });
        const bar = progress.appendChild(document.createElement('span'));
        const context = canvas.getContext('2d');
        // No canvas to draw on (too many in the page): the thumbnail stays.
        if (!context) return () => undefined;
        let frame = 0;
        let shown = false;

        const tick = () => {
            if (!container.isConnected) {
                stop();
                return;
            }
            const sheet = sheets[Math.floor(frame / perSheet)];
            if (!sheet.complete || !sheet.naturalWidth) return; // same frame again once its sheet is there
            const cell = frame % perSheet;
            context.drawImage(
                sheet,
                (cell % columns) * width,
                Math.floor(cell / columns) * height,
                width,
                height,
                0,
                0,
                width,
                height,
            );
            bar.style.width = `${((100 * (frame + 1)) / info.count).toFixed(1)}%`;
            if (!shown) {
                insertUnderMarks(container, canvas, progress);
                shown = true;
            }
            frame += step;
            if (frame >= info.count) frame = 0;
        };

        const timer = setInterval(tick, HOVER_FRAME_MS);
        const stop = () => {
            clearInterval(timer);
            canvas.remove();
            progress.remove();
        };
        tick();
        return stop;
    }
}

/** Puts `nodes` in a preview's box under its marks (badge, HR/LR, trickplay), over the thumbnail. */
export function insertUnderMarks(container: HTMLElement, ...nodes: Node[]): void {
    const before = container.querySelector(
        ':scope > .preview-marks, :scope > .resolution-mark, :scope > .trickplay-mark',
    );
    for (const node of nodes) container.insertBefore(node, before);
}
