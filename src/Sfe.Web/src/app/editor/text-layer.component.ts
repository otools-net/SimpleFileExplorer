import {
    afterRenderEffect,
    ChangeDetectionStrategy,
    Component,
    computed,
    ElementRef,
    input,
    output,
    signal,
    viewChild,
} from '@angular/core';
import { DrawTool } from './draw-tool';
import { Size, TextOperation } from './edits';
import { LINE_HEIGHT, textFont } from './text-edits';

/** A text being written: where it starts (picture pixels), what is typed, and whether it changes a text drawn. */
interface Draft {
    position: [number, number];
    text: string;
    changing?: boolean;
}

/**
 * The text tool's layer over the picture: a click places a text box there, in the picture's scale, colour and font.
 * Enter starts a new line; Ctrl+Enter, or a click elsewhere, places the text (`written`, an edit), and a click on the
 * picture then starts the next one; Esc drops it. `edit` opens it on a text already drawn, to change it. The editor's
 * keys and its Esc stay out of the box, and so does the browser's own right-click menu (a text field).
 */
@Component({
    selector: 'sfe-text-layer',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { style: 'display: contents' },
    template: `
        <div #layer class="text-layer" (pointerdown)="place($event)">
            @if (draft(); as draft) {
                <textarea
                    #box
                    class="text-draft"
                    rows="1"
                    spellcheck="false"
                    [attr.aria-label]="label"
                    [style.left.%]="percent(draft.position[0], size().width)"
                    [style.top.%]="percent(draft.position[1], size().height)"
                    [style.font]="font()"
                    [style.line-height]="lineHeight"
                    [style.color]="tool().colour()"
                    [style.width.ch]="columns()"
                    [rows]="rows()"
                    [value]="draft.text"
                    (input)="typed($event)"
                    (keydown)="onKey($event)"
                    (blur)="commit()"
                    (pointerdown)="$event.stopPropagation()"
                ></textarea>
            }
        </div>
    `,
})
export class TextLayerComponent {
    readonly tool = input.required<DrawTool>();
    /** The size of the picture, in pixels. */
    readonly size = input.required<Size>();
    readonly written = output<TextOperation>();
    /** A text being changed (`edit`) was emptied: it goes. */
    readonly cleared = output<void>();
    /** A text being changed was dropped with Esc: it stays as it was. */
    readonly dropped = output<void>();

    protected readonly label = $localize`Text to write on the picture`;
    protected readonly lineHeight = LINE_HEIGHT;
    protected readonly draft = signal<Draft | null>(null);
    /** The layer's width on the screen over the picture's: the text box is drawn at the picture's scale. */
    private readonly scale = signal(1);
    private readonly layer = viewChild.required<ElementRef<HTMLElement>>('layer');
    private readonly box = viewChild<ElementRef<HTMLTextAreaElement>>('box');

    protected readonly font = computed(() => textFont(this.tool().letters(this.size()) * this.scale()));
    protected readonly rows = computed(() => Math.max(1, (this.draft()?.text ?? '').split('\n').length));
    /** Wide enough for its longest line, and a little more for the next letter. */
    protected readonly columns = computed(() =>
        Math.max(4, ...(this.draft()?.text ?? '').split('\n').map((line) => line.length + 2)),
    );

    constructor() {
        // A new box takes the focus at once, so what is typed goes into it.
        let focused: Draft | null = null;
        afterRenderEffect(() => {
            const draft = this.draft();
            const box = this.box()?.nativeElement;
            if (draft && box && focused !== draft && document.activeElement !== box) box.focus();
            if (draft) focused = draft;
        });
    }

    /** A press on the picture: the text being written is placed, and a new box opens where it was pressed. */
    protected place(event: PointerEvent): void {
        if (event.button !== 0) return;
        event.preventDefault();
        this.commit();
        const box = this.layer().nativeElement.getBoundingClientRect();
        const { width, height } = this.size();
        if (!box.width || !box.height) return;
        this.scale.set(box.width / width);
        const x = Math.round(((event.clientX - box.left) / box.width) * width);
        const y = Math.round(((event.clientY - box.top) / box.height) * height);
        this.draft.set({ position: [x, y], text: '' });
    }

    /** Opens the box on a text already drawn, to change it (a double click with the select tool). */
    edit(text: TextOperation): void {
        this.commit();
        const box = this.layer().nativeElement.getBoundingClientRect();
        if (box.width) this.scale.set(box.width / this.size().width);
        this.draft.set({ position: text.position, text: text.lines.join('\n'), changing: true });
    }

    protected typed(event: Event): void {
        const draft = this.draft();
        if (draft) draft.text = (event.target as HTMLTextAreaElement).value;
        // A new object: the rows and columns follow.
        if (draft) this.draft.set({ ...draft });
    }

    /** Ctrl+Enter places the text; Esc drops it (not the editor); the editor's own keys stay out. */
    protected onKey(event: KeyboardEvent): void {
        const command = event.ctrlKey || event.metaKey;
        if (command && event.key.toLowerCase() === 's') {
            // Saving: the text is placed first, then the editor saves (the key goes on to it).
            this.commit();
            return;
        }
        if (event.key === 'Enter' && command) {
            event.preventDefault();
            this.commit();
        } else if (event.key === 'Escape') {
            event.preventDefault();
            const changing = this.draft()?.changing;
            this.draft.set(null);
            if (changing) this.dropped.emit();
        }
        event.stopPropagation();
    }

    /** The text written so far becomes an edit; an empty box is just closed. */
    commit(): void {
        const draft = this.draft();
        if (!draft) return;
        this.draft.set(null);
        const lines = draft.text.replace(/\s+$/, '').split('\n');
        if (lines.some((line) => line.trim()))
            this.written.emit(this.tool().textOperation(draft.position, lines, this.size()));
        else if (draft.changing) this.cleared.emit();
    }

    protected percent(value: number, total: number): number {
        return total ? (value / total) * 100 : 0;
    }
}
