import { WritableSignal } from '@angular/core';
import { CropDrag, dragRect, Handle, rectFromPoints } from './crop';
import { Rect, Size } from './edits';

/** What a crop frame's drag works on: the layer it is drawn on, the picture's size, the frame and its ratio. */
export interface CropFrameHost {
    /** The layer over the picture that takes the pointer; undefined while it isn't shown. */
    layer(): HTMLElement | undefined;
    /** The size of the picture with the edits applied, in pixels. */
    size(): Size;
    readonly crop: WritableSignal<Rect>;
    /** The width / height the frame keeps; null when it is free. */
    ratio(): number | null;
}

/**
 * The drags of `ImageEditorDialog`'s crop frame, in picture pixels (the stage shows the picture smaller or larger):
 * a side or corner sizes it, inside it moves it, outside it draws a new one.
 */
export class CropFrameDrag {
    private drag: CropDrag | null = null;

    constructor(private readonly host: CropFrameHost) {}

    /** A press on `handle` (null: outside the frame) with the main button starts a drag, if none is going on. */
    start(event: PointerEvent, handle: Handle | null): void {
        if (event.button !== 0 || this.drag) return;
        event.stopPropagation();
        event.preventDefault();
        const layer = this.host.layer();
        const box = layer?.getBoundingClientRect();
        if (!layer || !box?.width) return;
        const scale = this.host.size().width / box.width;
        this.drag = {
            pointerId: event.pointerId,
            handle,
            startX: event.clientX,
            startY: event.clientY,
            start: this.host.crop(),
            scale,
            origin: handle ? null : { x: (event.clientX - box.left) * scale, y: (event.clientY - box.top) * scale },
        };
        layer.setPointerCapture?.(event.pointerId);
    }

    move(event: PointerEvent): void {
        const drag = this.drag;
        if (!drag || event.pointerId !== drag.pointerId) return;
        const dx = (event.clientX - drag.startX) * drag.scale;
        const dy = (event.clientY - drag.startY) * drag.scale;
        const { size, ratio } = { size: this.host.size(), ratio: this.host.ratio() };
        // A drag has a handle, or an origin when it started outside the frame.
        const { origin, handle } = drag;
        if (origin) this.host.crop.set(rectFromPoints(origin, { x: origin.x + dx, y: origin.y + dy }, size, ratio));
        else if (handle) this.host.crop.set(dragRect(drag.start, handle, { x: dx, y: dy }, size, ratio));
    }

    end(event: PointerEvent): void {
        if (this.drag?.pointerId === event.pointerId) this.drag = null;
    }

    /** The picture closed: a drag going on is dropped. */
    cancel(): void {
        this.drag = null;
    }
}
