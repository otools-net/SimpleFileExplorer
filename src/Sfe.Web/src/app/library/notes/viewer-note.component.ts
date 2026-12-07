import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    inject,
    input,
    signal,
    ViewEncapsulation,
} from '@angular/core';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { FileNoteComponent } from './file-note.component';
import { FileNotes } from './file-notes.service';
import { noteFirstLine } from './note-render';

/** Whether the viewer shows descriptions opened (`open`) or folded to a line (anything else, the first time). */
export const VIEWER_NOTE_KEY = 'sfe.viewer.note';

/**
 * The description of the file shown in the viewer (agents/docs/features/descriptions.md): a strip under the media,
 * which takes its own room (the media gets smaller, never covered), folded to one line until it is opened. Shown only
 * for a file that has a description: one is started in the details panel or the properties sheet. A chunk of its own,
 * deferred by the viewer.
 */
@Component({
    selector: 'sfe-viewer-note',
    imports: [FileNoteComponent, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/notes.css',
    template: `
        @let file = item();
        @if (file && described()) {
            <section class="viewer-note" [class.open]="open()" aria-label="Description" i18n-aria-label>
                <button
                    type="button"
                    class="note-toggle"
                    title="Show or hide the description of this file."
                    i18n-title
                    [attr.aria-expanded]="open()"
                    (click)="toggle()"
                >
                    <strong i18n>Description</strong>
                    @if (!open()) {
                        <span class="note-preview">{{ preview() }}</span>
                    }
                    <svg sfeIcon="up"></svg>
                </button>
                @if (open()) {
                    <sfe-file-note [item]="file" />
                }
            </section>
        }
    `,
})
export class ViewerNoteComponent {
    private readonly notes = inject(FileNotes);

    readonly item = input<LibraryItem | null>(null);

    protected readonly open = signal(readPreference(VIEWER_NOTE_KEY) === 'open');

    protected readonly described = computed(() => {
        const item = this.item();
        return this.notes.isLibraryFile(item) && this.notes.isDescribed(item);
    });
    protected readonly preview = computed(() => {
        const item = this.item();
        const text = item ? this.notes.known(item.path)?.text : null;
        return text ? noteFirstLine(text) : '';
    });

    constructor() {
        // The folded line shows the text's first line: the text is read even while folded.
        effect((onCleanup) => {
            const item = this.item();
            if (!item || !this.described() || this.notes.known(item.path)) return;
            const request = new AbortController();
            this.notes.load(item.path, request.signal).catch(() => undefined);
            onCleanup(() => request.abort());
        });
    }

    protected toggle(): void {
        this.setOpen(!this.open());
    }

    private setOpen(open: boolean): void {
        this.open.set(open);
        writePreference(VIEWER_NOTE_KEY, open ? 'open' : 'closed');
    }
}
