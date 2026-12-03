import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { copyText } from '../../core/copy-path.service';
import { LibraryItem } from '../../core/models/models';
import { TextFile } from '../format.models';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FILE_VIEW_HOST, FileFormat } from '../formats';
import { ReadingPanelComponent } from '../reading/reading-panel.component';
import { ReadingService } from '../reading/reading.service';
import { TextEditor } from '../text/codemirror';
import { textDetails, textFailure } from '../text/text-document';
import { TextEditActionsComponent, TextEditBarComponent } from '../text/text-edit.component';
import { MenuEntry } from '../../menus/context-menu';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../../menus/overflow-row';
import { findEntry, lineNumbersEntry, modesEntry, readingEntry } from '../toolbar-entries';
import { TextSession } from '../text/text-session';
import {
    CHUNK,
    formatEdits,
    JsonProblem,
    JsonRow,
    pathLabel,
    previewOf,
    sizeOf,
    sourceOf,
    valueClass,
} from './json-tree';
import { FILE_SOURCE } from '../file-source';
import { jsonTexts, matchCount, problemLine, showMoreLabel, shownOf } from './json-texts';
import { JsonOutline } from './json-outline';
import { treeKeyIndex } from './json-tree-keys';
import { textSizeStep } from '../reading/text-size-key';

export type JsonMode = 'tree' | 'source' | 'split';
export const JSON_MODE_KEY = 'sfe.json.mode';
/** How long typing pauses before the tree shows the source again. */
const PARSE_DELAY_MS = 300;

let views = 0;

/**
 * A JSON file (agents/docs/features/json-viewer.md): a tree of its members (open and close, filter, the path and value
 * of the one selected), its source (CodeMirror, as the text view), or both side by side; the code reading preferences.
 * Parsed by `jsonc-parser`: in the order written, numbers as written, comments and trailing commas allowed. Edit
 * changes the source, the tree following as it is typed (agents/docs/features/text-editor.md). The tree's state is
 * `JsonOutline`'s, its keys `treeKeyIndex`'s.
 */
@Component({
    selector: 'sfe-json-view',
    imports: [
        IconComponent,
        ReadingPanelComponent,
        TextEditActionsComponent,
        TextEditBarComponent,
        OverflowRowDirective,
        OverflowItemDirective,
        OverflowMoreComponent,
    ],
    providers: [TextSession],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view json-view',
        'data-owns-keys': '',
        '[attr.data-reader-theme]': 'reading.preferences().theme',
        '[attr.data-mode]': 'mode()',
        '[style]': 'style()',
        '(keydown)': 'onKeydown($event)',
        '(window:keydown)': 'onWindowKeydown($event)',
    },
    templateUrl: './json-view.component.html',
})
export class JsonViewComponent {
    private readonly api = inject(Api);
    private readonly fileSource = inject(FILE_SOURCE);
    protected readonly session = inject(TextSession);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly fileHost = inject(FILE_VIEW_HOST);
    protected readonly reading = inject(ReadingService);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed (a new file, a copy just saved). */
    readonly edit = input(false);
    private readonly tree = viewChild<ElementRef<HTMLElement>>('tree');
    private readonly filterBox = viewChild<ElementRef<HTMLInputElement>>('filterBox');
    private readonly source = viewChild.required<ElementRef<HTMLElement>>('source');

    private readonly prefix = `json-${++views}`;

    protected readonly modes: readonly { id: JsonMode; label: string; title: string }[] = jsonTexts.modes();
    protected readonly texts = jsonTexts;
    protected readonly matchCount = matchCount;
    protected readonly showMoreLabel = showMoreLabel;
    protected readonly shownOf = shownOf;
    protected readonly mode = signal<JsonMode>(readMode());
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    protected readonly message = signal('');
    private readonly offerDownload = signal(false);
    protected readonly panelOpen = signal(false);
    private readonly outline = new JsonOutline();
    /** The document as last parsed (as loaded, or as typed). */
    protected readonly document = this.outline.document;
    protected readonly query = this.outline.query;
    protected readonly filtered = this.outline.filtered;
    protected readonly selected = this.outline.selected;
    protected readonly problems = this.outline.problems;
    protected readonly rows = this.outline.rows;
    protected readonly selectedRow = this.outline.selectedRow;
    /** The source's editor, made the first time the source is shown. */
    protected readonly sourceEditor = signal<TextEditor | null>(null);
    private parseLater: ReturnType<typeof setTimeout> | undefined;
    /** The toolbar's buttons in its "⋯" menu, when they don't fit (the editing actions and the fields stay). */
    protected readonly more = {
        format: (): MenuEntry => ({
            id: 'format',
            label: jsonTexts.format(),
            icon: 'format',
            title: jsonTexts.formatHint(),
            disabled: !this.document()?.root || !!this.problems().length,
            run: () => this.formatSource(),
        }),
        mode: (): MenuEntry => modesEntry(this.modes, this.mode(), (mode) => this.setMode(mode)),
        openAll: (): MenuEntry => ({
            id: 'openAll',
            label: jsonTexts.openAll(),
            icon: 'unfold',
            title: jsonTexts.openAllHint(),
            disabled: !this.document()?.root,
            run: () => this.openAll(),
        }),
        closeAll: (): MenuEntry => ({
            id: 'closeAll',
            label: jsonTexts.closeAll(),
            icon: 'fold',
            title: jsonTexts.closeAllHint(),
            disabled: !this.document()?.root,
            run: () => this.closeAll(),
        }),
        lineNumbers: (): MenuEntry => lineNumbersEntry(this.own().lineNumbers, () => this.toggleLineNumbers()),
        find: (): MenuEntry => findEntry(this.state() !== 'ready', () => this.sourceEditor()?.find()),
        reading: (): MenuEntry => readingEntry(this.panelOpen(), () => this.panelOpen.set(!this.panelOpen())),
    };

    protected readonly own = computed(() => this.reading.preferences().code);
    protected readonly style = computed(() => this.reading.style('code'));
    protected readonly activeId = computed(() => {
        const id = this.selected();
        const index = id === null ? -1 : this.rows().findIndex((row) => row.id === id);
        return index >= 0 ? this.domId(index) : null;
    });
    protected readonly downloadUrl = computed(() =>
        this.offerDownload() && this.fileHost.can(Rights.download) ? this.fileSource.download(this.item()) : null,
    );
    protected readonly details = computed(() => {
        const file = this.session.file();
        const document = this.document();
        const strict = !document || document.strict || !!document.problems.length;
        return file ? textDetails(file, jsonTexts.kind(strict)) : '';
    });

    constructor() {
        const abort = new AbortController();
        inject(DestroyRef).onDestroy(() => {
            abort.abort();
            clearTimeout(this.parseLater);
            this.outline.dispose();
            this.sourceEditor()?.destroy();
        });
        effect(() => {
            const item = this.item();
            untracked(() => void this.load(item, abort.signal));
        });
        // The source's editor, once it is shown, and the code preferences on it.
        effect(() => {
            const ready = this.state() === 'ready';
            const mode = this.mode();
            const { wrap, lineNumbers } = this.own();
            untracked(() => {
                if (ready && mode !== 'tree') this.editor()?.configure({ wrap, lineNumbers });
            });
        });
        // Editing needs the source: beside the tree, when only the tree was shown.
        effect(() => {
            if (this.session.editing() && untracked(this.mode) === 'tree') untracked(() => this.mode.set('split'));
        });
        // The tree follows the source as it is typed, once typing pauses.
        effect(() => {
            if (!this.session.revision()) return;
            clearTimeout(this.parseLater);
            this.parseLater = setTimeout(() => {
                // The source as typed; read again (changed elsewhere) without the source shown: the file's.
                const text = this.sourceEditor()?.text() ?? this.session.file()?.text;
                if (text !== undefined) this.outline.parse(text, false);
            }, PARSE_DELAY_MS);
        });
        effect(() => {
            this.style();
            this.reading.linkFonts('code');
            untracked(() => this.sourceEditor()?.remeasure());
        });
    }

    protected domId(index: number): string {
        return `${this.prefix}-${index}`;
    }

    protected readonly size = (row: JsonRow): string => sizeOf(row.node);
    protected readonly preview = (row: JsonRow): string => previewOf(row.node, this.document()?.text ?? '');
    protected readonly value = (row: JsonRow): string => sourceOf(row.node, this.document()?.text ?? '');
    protected readonly valueClass = (row: JsonRow): string => `json-value ${valueClass(row.node)}`;
    protected readonly problemLine = (problem: JsonProblem): string => problemLine(problem, this.problems().length - 1);
    protected readonly path = (row: JsonRow): string => pathLabel(row.id);
    protected readonly nextChunk = (more: { shown: number; total: number }): number =>
        Math.min(CHUNK, more.total - more.shown);

    protected setMode(mode: JsonMode): void {
        this.mode.set(mode);
        writePreference(JSON_MODE_KEY, mode);
        if (mode !== 'tree' && this.state() === 'ready') this.editor();
    }

    protected toggleLineNumbers(): void {
        this.reading.update('code', { lineNumbers: !this.own().lineNumbers });
    }

    protected select(row: JsonRow): void {
        this.selected.set(row.id);
        this.tree()?.nativeElement.focus({ preventScroll: true });
    }

    protected toggle(row: JsonRow, event?: Event): void {
        event?.stopPropagation();
        this.selected.set(row.id);
        this.outline.setOpen(row, !row.expanded);
    }

    protected readonly showMore = (row: JsonRow): void => this.outline.showMore(row);
    /** Opens everything under the member selected (the whole tree from the root), as far as a few thousand rows. */
    protected readonly openAll = (): void => this.outline.openAll();
    protected readonly closeAll = (): void => this.outline.closeAll();
    protected readonly setQuery = (query: string): void => this.outline.setQuery(query);

    protected onFilterKeydown(event: KeyboardEvent): void {
        if (event.key === 'Escape' && this.query()) {
            event.preventDefault();
            event.stopPropagation();
            this.setQuery('');
        } else if (event.key === 'Enter' || event.key === 'ArrowDown') {
            event.preventDefault();
            this.tree()?.nativeElement.focus();
            if (this.selected() === null && this.rows().length) this.selected.set(this.rows()[0].id);
        }
    }

    /** The member in the source, selected (a property with its key), beside the tree when only the tree is shown. */
    protected showInSource(row: JsonRow): void {
        const node = row.node.parent?.type === 'property' ? row.node.parent : row.node;
        this.showOffset(node.offset, node.offset + node.length);
    }

    protected showOffset(from: number, to: number): void {
        if (this.mode() === 'tree') this.setMode('split');
        const editor = this.editor();
        // Once shown: a hidden editor has nothing to scroll.
        setTimeout(() => {
            editor?.select(from, to);
            editor?.focus();
        });
    }

    protected async copyPath(row: JsonRow): Promise<void> {
        await copyText(pathLabel(row.id));
        this.toasts.show(jsonTexts.pathCopied(pathLabel(row.id)));
    }

    protected async copyValue(row: JsonRow): Promise<void> {
        const text = this.document()?.text ?? '';
        await copyText(text.slice(row.node.offset, row.node.offset + row.node.length));
        this.toasts.show(jsonTexts.valueCopied(pathLabel(row.id)));
    }

    /** Lays the source out again (an edit: undone with Ctrl+Z). */
    protected formatSource(): void {
        const editor = this.sourceEditor();
        if (!editor || !this.session.editing()) return;
        editor.edit(formatEdits(editor.text()));
    }

    /** Arrows move and open as in a tree of files; Enter shows the member in the source, `*` opens all under it. */
    protected onTreeKeydown(event: KeyboardEvent): void {
        if (event.ctrlKey || event.metaKey || event.altKey) return;
        const rows = this.rows().filter((row) => !row.more);
        if (!rows.length) return;
        const selected = rows.findIndex((row) => row.id === this.selected());
        const index = treeKeyIndex(event.key, rows, selected, {
            setOpen: (row, open) => this.outline.setOpen(row, open),
            showInSource: (row) => this.showInSource(row),
            openAll: () => this.openAll(),
        });
        if (index === null) return;
        event.preventDefault();
        const next =
            this.rows().filter((shown) => !shown.more)[Math.max(0, Math.min(index, rows.length - 1))] ?? rows[0];
        this.selected.set(next.id);
        setTimeout(() => {
            const active = this.activeId();
            const element = active ? this.tree()?.nativeElement.querySelector(`#${CSS.escape(active)}`) : null;
            element?.scrollIntoView?.({ block: 'nearest' });
        });
    }

    /** Ctrl+= / Ctrl+− / Ctrl+0 inside the view: the text's size, rather than the whole page's zoom. */
    protected onKeydown(event: KeyboardEvent): void {
        const step = textSizeStep(event);
        if (step === null) return;
        event.preventDefault();
        this.reading.changeSize('code', step);
    }

    /** Ctrl+F filters the tree when only it is shown, finds in the source otherwise; Ctrl+Alt+G goes to a line. */
    protected onWindowKeydown(event: KeyboardEvent): void {
        if (this.session.handleKey(event)) return;
        if (event.defaultPrevented || this.state() !== 'ready' || !(event.ctrlKey || event.metaKey) || event.shiftKey)
            return;
        const key = event.key.toLowerCase();
        const editor = this.sourceEditor();
        if (key === 'f' && !event.altKey) {
            event.preventDefault();
            if (this.mode() === 'tree' || !editor) {
                this.filterBox()?.nativeElement.focus();
                this.filterBox()?.nativeElement.select();
            } else editor.find();
        } else if (key === 'g' && event.altKey && editor && this.mode() !== 'tree') {
            event.preventDefault();
            editor.goToLine();
        }
    }

    private async load(item: LibraryItem, cancel: AbortSignal): Promise<void> {
        if (this.state() !== 'loading' || this.session.file()) return;
        let file: TextFile;
        try {
            file = await this.fileSource.textFile(item, cancel);
        } catch (error) {
            if (cancel.aborted) return;
            const failure = textFailure(error);
            this.offerDownload.set(failure.offerDownload);
            this.message.set(failure.message);
            this.state.set('failed');
            return;
        }
        if (cancel.aborted) return;
        this.session.attach(item, file);
        this.outline.parse(file.text, true);
        this.state.set('ready');
        if (this.mode() !== 'tree') this.editor();
        if (untracked(this.edit)) this.session.startEdit();
    }

    /** The source's editor, made now when it isn't yet. */
    private editor(): TextEditor | null {
        const existing = this.sourceEditor();
        const file = this.session.file();
        if (existing || !file) return existing;
        const { wrap, lineNumbers } = this.own();
        const created = new TextEditor(this.source().nativeElement, {
            text: file.text,
            name: 'source.json',
            wrap,
            lineNumbers,
            ...this.session.editorOptions(),
        });
        this.session.setEditor(created);
        this.sourceEditor.set(created);
        void created.setLanguage('source.json').catch(() => undefined);
        return created;
    }
}

function readMode(): JsonMode {
    const stored = readPreference(JSON_MODE_KEY);
    return stored === 'source' || stored === 'split' ? stored : 'tree';
}
