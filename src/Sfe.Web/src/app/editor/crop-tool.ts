import { computed, signal } from '@angular/core';
import { aspectHint, flipHint } from './editor-texts';
import { aspectRatio, clampRect, fitAspect, flipAspect, fullRect, largestAround, sameRect } from './crop';
import { CropFrameDrag } from './crop-frame-drag';
import { CropOperation, Rect, Size } from './edits';

/** What the crop tool reads of the editor. */
export interface CropToolHost {
    /** The size of the picture with the edits applied, in pixels. */
    size(): Size;
    /** The crop tool is the one in use. */
    active(): boolean;
}

/**
 * The picture editor's crop tool: its frame (in pixels of the current result), its aspect ratio, the frame's drags
 * (`CropFrameDrag`) and the numbers typed for it. `operation()` is the crop the frame asks for; the editor applies it.
 * Shown by `CropFrameComponent` (the frame over the picture) and `CropPanelComponent` (ratios, numbers, buttons).
 */
export class CropTool {
    readonly crop = signal<Rect>({ x: 0, y: 0, width: 0, height: 0 });
    readonly aspect = signal('free');
    /** The layer over the picture that takes the pointer, set by `CropFrameComponent` while it is shown. */
    readonly layer = signal<HTMLElement | undefined>(undefined);
    readonly frame = new CropFrameDrag({
        layer: () => this.layer(),
        size: () => this.host.size(),
        crop: this.crop,
        ratio: () => this.ratio(),
    });

    /** The current ratio the other way round (16:9 → 9:16); null without one. */
    readonly flipped = computed(() => flipAspect(this.aspect()));
    readonly isPortrait = computed(() => {
        const ratio = aspectRatio(this.aspect(), this.host.size());
        return ratio !== null && ratio < 1;
    });
    readonly flipHint = computed(() => flipHint(this.flipped(), this.isPortrait()));
    /** The frame leaves part of the picture out: Save applies it first. */
    readonly pending = computed(
        () => this.host.active() && this.host.size().width > 0 && !sameRect(this.crop(), fullRect(this.host.size())),
    );

    constructor(private readonly host: CropToolHost) {}

    /** The width / height the frame keeps; null when it is free. */
    ratio(): number | null {
        return aspectRatio(this.aspect(), this.host.size());
    }

    /** The frame around the whole picture, at the ratio chosen. */
    frameAll(): void {
        this.crop.set(fitAspect(fullRect(this.host.size()), this.ratio(), this.host.size()));
    }

    /** "Whole picture": the frame around all of it, whatever the ratio. */
    wholePicture(): void {
        this.crop.set(fullRect(this.host.size()));
    }

    /** The crop the frame asks for; null when it keeps the whole picture. */
    operation(): CropOperation | null {
        return this.pending() ? { kind: 'crop', rect: this.crop() } : null;
    }

    /** A ratio picked: the largest frame of that shape, around the centre of the current one (Free keeps the frame). */
    setAspect(id: string): void {
        this.aspect.set(id);
        this.crop.set(largestAround(this.crop(), aspectRatio(id, this.host.size()), this.host.size()));
    }

    /** The same ratio, between landscape and portrait (16:9 ↔ 9:16), the frame keeping its centre. */
    flipAspect(): void {
        const flipped = this.flipped();
        if (flipped) this.setAspect(flipped);
    }

    /** The shape drawn on a ratio's button (CSS aspect-ratio); the free one is square, dashed. */
    shapeOf(id: string): number {
        const size = this.host.size();
        return aspectRatio(id, size.width ? size : { width: 1, height: 1 }) ?? 1;
    }

    aspectHint([id, label]: [string, string]): string {
        return aspectHint(id, label, this.host.size());
    }

    /** A number typed for the frame: the others follow the aspect ratio and the picture's edges. */
    setField(field: keyof Rect, text: string): void {
        const value = Number(text);
        const current = this.crop();
        if (text.trim() === '' || !Number.isFinite(value)) {
            this.crop.set({ ...current });
            return;
        }
        const size = this.host.size();
        const ratio = this.ratio();
        const next = { ...current, [field]: value };
        if (ratio && field === 'width') next.height = value / ratio;
        else if (ratio && field === 'height') next.width = value * ratio;
        this.crop.set(ratio ? fitAspect(clampRect(next, size), ratio, size) : clampRect(next, size));
    }
}
