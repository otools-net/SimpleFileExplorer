import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    ElementRef,
    inject,
    input,
    linkedSignal,
    signal,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { FileNote, LibraryItem } from '../../core/models/models';
import { MarkdownLinks } from '../../formats/markdown/markdown';
import { FileNotes, MAX_NOTE_LENGTH } from './file-notes.service';
import { renderNote } from './note-render';
import { noteByline, noteLength, noteLoadFailed, noteSaveFailed, noteTooLong } from './note-texts';

/**
 * A file's description (agents/docs/features/descriptions.md), rendered from its Markdown, with who wrote it and when;
 * written in place by whoever may (`files.describe` where the file is). Used in the details panel, the properties
 * sheet and under the viewer. The text comes from `initial` when the answer around it had it, else from `FileNotes`
 * (read once when the file is known to have one).
 */
@Component({
    selector: 'sfe-file-note',
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/notes.css',
    templateUrl: './file-note.component.html',
    host: { class: 'file-note' },
})
export class FileNoteComponent {
    private readonly config = inject(ConfigService);
    protected readonly notes = inject(FileNotes);

    readonly item = input.required<LibraryItem>();
    /** The description an answer around gave (the properties, the details); undefined when none was asked. */
    readonly initial = input<FileNote | null | undefined>(undefined);

    private readonly body = viewChild<ElementRef<HTMLElement>>('body');
    private readonly editor = viewChild<ElementRef<HTMLTextAreaElement>>('editor');

    protected readonly max = MAX_NOTE_LENGTH;
    protected readonly loadError = signal<string | null>(null);
    /** The description shown: this tab's copy, else the one given, else none. */
    protected readonly note = computed<FileNote | null>(() => {
        const path = this.item().path;
        const known = this.notes.known(path);
        if (known) return known;
        const initial = this.initial();
        return initial && initial.path === path ? initial : null;
    });
    protected readonly text = computed(() => this.note()?.text ?? '');
    protected readonly byline = computed(() => {
        const note = this.note();
        return note?.text ? noteByline(note) : '';
    });
    protected readonly canEdit = computed(() => this.notes.canDescribe(this.item()));

    /** Writing: the text being written; null when not. A new file stops it. */
    protected readonly draft = linkedSignal<string, string | null>({
        source: () => this.item().path,
        computation: () => null,
    });
    protected readonly saving = signal(false);
    protected readonly saveError = signal<string | null>(null);
    protected readonly length = computed(() => noteLength(this.draft()?.length ?? 0, MAX_NOTE_LENGTH));
    protected readonly tooLong = computed(() => (this.draft()?.length ?? 0) > MAX_NOTE_LENGTH);
    protected readonly tooLongText = noteTooLong(MAX_NOTE_LENGTH);
    protected readonly unchanged = computed(() => (this.draft() ?? '').trim() === this.text().trim());

    private readonly links: MarkdownLinks = {
        file: (path) => this.config.links.file(path),
        view: (path) => this.config.links.view(path),
        folder: (path) => `./?${new URLSearchParams({ path })}`,
        viewable: () => true,
    };

    constructor() {
        effect((onCleanup) => {
            const item = this.item();
            if (this.initial() !== undefined || this.notes.known(item.path) || !this.notes.isDescribed(item)) return;
            const request = new AbortController();
            this.loadError.set(null);
            this.notes.load(item.path, request.signal).catch((error: Error) => {
                if (!request.signal.aborted) this.loadError.set(noteLoadFailed(error.message));
            });
            onCleanup(() => request.abort());
        });
        effect(() => {
            const body = this.body()?.nativeElement;
            if (body) body.replaceChildren(renderNote(this.text(), this.item().path, this.links));
        });
    }

    /** Starts writing, from the description there is. */
    edit(): void {
        this.saveError.set(null);
        this.draft.set(this.text());
        setTimeout(() => this.editor()?.nativeElement.focus());
    }

    protected cancel(): void {
        this.draft.set(null);
        this.saveError.set(null);
    }

    /** Empties the text: saving then takes the description away. */
    protected clear(): void {
        this.draft.set('');
        this.editor()?.nativeElement.focus();
    }

    protected async save(): Promise<void> {
        const draft = this.draft();
        if (draft === null || this.tooLong() || this.saving()) return;
        this.saving.set(true);
        this.saveError.set(null);
        try {
            await this.notes.save(this.item().path, draft);
            this.draft.set(null);
        } catch (error) {
            this.saveError.set(noteSaveFailed((error as Error).message));
        } finally {
            this.saving.set(false);
        }
    }

    protected onKeydown(event: KeyboardEvent): void {
        // The listing's and the viewer's keys don't act while a description is written.
        event.stopPropagation();
        if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) {
            event.preventDefault();
            void this.save();
        } else if (event.key === 'Escape') {
            event.preventDefault();
            this.cancel();
        }
    }
}
