import { Directive, inject } from '@angular/core';
import { DETAILS_WIDTH, DetailsPanel } from './details-panel.service';

/** How far (px) an arrow key moves the panel's edge. */
const STEP = 16;

/**
 * The left edge of the details panel, which changes its width: dragged with the mouse or a finger, or moved with the
 * arrow keys once it has the focus (Home and End: narrowest and widest). The width is kept for this browser when the
 * drag ends.
 */
@Directive({
    selector: '[sfeDetailsResize]',
    host: {
        role: 'separator',
        tabindex: '0',
        'aria-orientation': 'vertical',
        '[attr.aria-valuenow]': 'panel.width()',
        '[attr.aria-valuemin]': 'min',
        '[attr.aria-valuemax]': 'max',
        '(pointerdown)': 'start($event)',
        '(pointermove)': 'move($event)',
        '(pointerup)': 'end($event)',
        '(pointercancel)': 'end($event)',
        '(keydown)': 'byKey($event)',
    },
})
export class DetailsResizeDirective {
    protected readonly panel = inject(DetailsPanel);
    protected readonly min = DETAILS_WIDTH.min;
    protected readonly max = DETAILS_WIDTH.max;

    /** Where the drag started: the pointer's x and the width then. */
    private drag: { x: number; width: number } | null = null;

    protected start(event: PointerEvent): void {
        if (event.button !== 0) return;
        event.preventDefault();
        (event.currentTarget as Element).setPointerCapture?.(event.pointerId);
        this.drag = { x: event.clientX, width: this.panel.width() };
    }

    protected move(event: PointerEvent): void {
        // The panel is on the right: moving its left edge to the left widens it.
        if (this.drag) this.panel.resize(this.drag.width + this.drag.x - event.clientX);
    }

    protected end(event: PointerEvent): void {
        if (!this.drag) return;
        this.move(event);
        this.drag = null;
        this.panel.resize(this.panel.width(), true);
    }

    protected byKey(event: KeyboardEvent): void {
        const widths: Record<string, number> = {
            ArrowLeft: this.panel.width() + STEP,
            ArrowRight: this.panel.width() - STEP,
            Home: this.min,
            End: this.max,
        };
        const width = widths[event.key];
        if (width === undefined) return;
        event.preventDefault();
        event.stopPropagation();
        this.panel.resize(width, true);
    }
}
