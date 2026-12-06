import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { sectionAt, TimelineLayout } from './timeline-layout';
import { sectionShortTitle } from './timeline-texts';

/** A year's mark on the scrubber, at a fraction of its height. */
interface YearMark {
    label: string;
    /** Percent of the scrubber's height. */
    at: number;
}

/** Marks closer than this to the one above (in percent of the height) are left out. */
const MARK_ROOM = 3;

/**
 * The bar at the right of the timeline (agents/docs/features/timeline.md): the years at their places, and a thumb
 * showing where the screen is. Pressing or dragging anywhere on it goes to that place at once; the month under the
 * pointer shows in a bubble. On a phone only the thumb shows until it is dragged (`timeline.css`).
 */
@Component({
    selector: 'sfe-timeline-scrubber',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'timeline-scrubber',
        role: 'slider',
        '[attr.aria-label]': 'label',
        'aria-orientation': 'vertical',
        '[attr.aria-valuemin]': '0',
        '[attr.aria-valuemax]': '100',
        '[attr.aria-valuenow]': 'thumbAt()',
        '[attr.aria-valuetext]': 'thumbText()',
        '[class.dragging]': 'dragging()',
        '(pointerdown)': 'press($event)',
        '(pointermove)': 'move($event)',
        '(pointerup)': 'release($event)',
        '(pointercancel)': 'release($event)',
        '(pointerleave)': 'leave()',
    },
    template: `
        @for (mark of years(); track mark.label) {
            <span class="timeline-year" [style.top.%]="mark.at">{{ mark.label }}</span>
        }
        <span class="timeline-thumb" [style.--at]="thumbAt()" [title]="thumbTitle"></span>
        @if (bubble(); as bubble) {
            <span class="timeline-bubble" [style.top.%]="bubble.at">{{ bubble.label }}</span>
        }
    `,
})
export class TimelineScrubberComponent {
    readonly layout = input.required<TimelineLayout>();
    /** The top of the screen, in pixels from the top of the timeline. */
    readonly screenTop = input.required<number>();
    /** Go to this place: pixels from the top of the timeline. */
    readonly seek = output<number>();

    protected readonly dragging = signal(false);
    private readonly pointer = signal<number | null>(null);
    protected readonly label = $localize`:the timeline's scrollbar:Dates taken`;
    protected readonly thumbTitle = $localize`Drag to go to another month or year.`;

    /** The newest month of each year (and the files without a date), where they start. */
    protected readonly years = computed(() => {
        const { sections, height } = this.layout();
        const marks: YearMark[] = [];
        for (const section of sections) {
            const label = section.year === null ? sectionShortTitle(section) : String(section.year);
            const at = (section.top / Math.max(1, height)) * 100;
            const last = marks.at(-1);
            if (last?.label === label || (last && at - last.at < MARK_ROOM)) continue;
            marks.push({ label, at });
        }
        return marks;
    });
    protected readonly thumbAt = computed(() =>
        Math.round((Math.min(this.screenTop(), this.layout().height) / Math.max(1, this.layout().height)) * 100),
    );
    protected readonly thumbText = computed(() => this.monthAt(this.screenTop()));
    /** The month under the pointer (hovered or dragged). */
    protected readonly bubble = computed(() => {
        const fraction = this.pointer();
        if (fraction === null) return null;
        return { at: fraction * 100, label: this.monthAt(fraction * this.layout().height) };
    });

    protected press(event: PointerEvent): void {
        if (event.button !== 0) return;
        event.preventDefault();
        holdPointer(event);
        this.dragging.set(true);
        this.go(event);
    }

    protected move(event: PointerEvent): void {
        if (this.dragging()) this.go(event);
        else if (event.pointerType === 'mouse') this.pointer.set(this.fractionOf(event));
    }

    protected release(event: PointerEvent): void {
        if (!this.dragging()) return;
        this.dragging.set(false);
        this.pointer.set(null);
        if ((event.currentTarget as Element).hasPointerCapture?.(event.pointerId))
            (event.currentTarget as Element).releasePointerCapture(event.pointerId);
    }

    protected leave(): void {
        if (!this.dragging()) this.pointer.set(null);
    }

    private go(event: PointerEvent): void {
        const fraction = this.fractionOf(event);
        this.pointer.set(fraction);
        this.seek.emit(fraction * this.layout().height);
    }

    private fractionOf(event: PointerEvent): number {
        const box = (event.currentTarget as Element).getBoundingClientRect();
        return Math.min(1, Math.max(0, (event.clientY - box.top) / Math.max(1, box.height)));
    }

    private monthAt(y: number): string {
        const layout = this.layout();
        const section = layout.sections[sectionAt(layout, y)];
        return section ? sectionShortTitle(section) : '';
    }
}

/** The bar keeps the pointer while it is dragged, also past its edges (a pointer the browser doesn't know: left). */
function holdPointer(event: PointerEvent): void {
    try {
        (event.currentTarget as Element).setPointerCapture?.(event.pointerId);
    } catch {
        /* not an active pointer (an event made by a script) */
    }
}
