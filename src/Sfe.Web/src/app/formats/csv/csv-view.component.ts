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
import { extensionOf, FILE_VIEW_HOST, FileFormat } from '../formats';
import { ReadingPanelComponent } from '../reading/reading-panel.component';
import { ReadingService } from '../reading/reading.service';
import { TextEditor } from '../text/codemirror';
import { textDetails, textFailure } from '../text/text-document';
import { TextEditActionsComponent, TextEditBarComponent } from '../text/text-edit.component';
import { MenuEntry } from '../../menus/context-menu';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../../menus/overflow-row';
import { findEntry, lineNumbersEntry, modesEntry, readingEntry } from '../toolbar-entries';
import { TextSession } from '../text/text-session';
import { VirtualRows } from '../virtual-rows';
import { delimiterFor, DELIMITERS } from './csv-table';
import { FILE_SOURCE } from '../file-source';
import { CellPlace, movedCell } from './csv-keys';
import { csvTexts, problemLine, separatorHint, separatorLabel, sortHint } from './csv-texts';
import { CsvGrid } from './csv-grid';
import { textSizeStep } from '../reading/text-size-key';

export { CSV_HEADER_KEY } from './csv-grid';

export type CsvMode = 'table' | 'source' | 'split';
export const CSV_MODE_KEY = 'sfe.csv.mode';
/** How long typing pauses before the table shows the source again. */
const PARSE_DELAY_MS = 300;

/**
 * A CSV or TSV file (agents/docs/features/csv-viewer.md): a table (papaparse; the first row as header or not, the
 * separator guessed or chosen), sorted by a column, filtered, only the rows shown drawn (`VirtualRows`); its source
 * (CodeMirror), or both side by side; the code reading preferences. Edit changes the source, the table following as
 * it is typed (agents/docs/features/text-editor.md).
 */
@Component({
    selector: 'sfe-csv-view',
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
        class: 'text-view csv-view',
        'data-owns-keys': '',
        '[attr.data-reader-theme]': 'reading.preferences().theme',
        '[attr.data-mode]': 'mode()',
        '[style]': 'style()',
        '(keydown)': 'onKeydown($event)',
        '(window:keydown)': 'onWindowKeydown($event)',
    },
    templateUrl: './csv-view.component.html',
})
export class CsvViewComponent {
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
    private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
    private readonly head = viewChild<ElementRef<HTMLElement>>('head');
    private readonly filterBox = viewChild<ElementRef<HTMLInputElement>>('filterBox');
    private readonly source = viewChild.required<ElementRef<HTMLElement>>('source');

    protected readonly modes: readonly { id: CsvMode; label: string; title: string }[] = csvTexts.modes();
    protected readonly texts = csvTexts;
    protected readonly separatorLabel = separatorLabel;
    protected readonly sortHint = sortHint;
    protected readonly delimiters = DELIMITERS;
    protected readonly virtual = new VirtualRows(() => this.scroller()?.nativeElement ?? null);
    protected readonly grid = new CsvGrid(() => this.virtual.scrollTo(0, 'start'));
    protected readonly mode = signal<CsvMode>(readMode());
    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    protected readonly message = signal('');
    private readonly offerDownload = signal(false);
    protected readonly panelOpen = signal(false);
    /** The source's editor, made the first time the source is shown. */
    protected readonly sourceEditor = signal<TextEditor | null>(null);
    private parseLater: ReturnType<typeof setTimeout> | undefined;
    /** The toolbar's buttons in its "⋯" menu, when they don't fit (the editing actions and the fields stay). */
    protected readonly more = {
        mode: (): MenuEntry => modesEntry(this.modes, this.mode(), (mode) => this.setMode(mode)),
        header: (): MenuEntry => ({
            id: 'header',
            label: csvTexts.header(),
            icon: 'rows',
            title: csvTexts.headerHint(),
            checked: this.grid.header(),
            run: () => this.grid.toggleHeader(),
        }),
        separator: (): MenuEntry => ({
            id: 'separator',
            label: csvTexts.separator(),
            icon: 'rows',
            title: csvTexts.separatorHint(),
            submenu: () =>
                this.delimiters.map((choice) => ({
                    id: `separator-${choice.key}`,
                    label: separatorLabel(choice.key),
                    icon: 'rows',
                    title: separatorHint(choice.key),
                    checked: choice.id === this.grid.delimiter(),
                    run: () => this.grid.setDelimiter(choice.id),
                })),
        }),
        lineNumbers: (): MenuEntry => lineNumbersEntry(this.own().lineNumbers, () => this.toggleLineNumbers()),
        find: (): MenuEntry => findEntry(this.state() !== 'ready', () => this.sourceEditor()?.find()),
        reading: (): MenuEntry => readingEntry(this.panelOpen(), () => this.panelOpen.set(!this.panelOpen())),
    };

    protected readonly own = computed(() => this.reading.preferences().code);
    protected readonly style = computed(() => this.reading.style('code'));
    protected readonly downloadUrl = computed(() =>
        this.offerDownload() && this.fileHost.can(Rights.download) ? this.fileSource.download(this.item()) : null,
    );
    protected readonly details = computed(() => {
        const file = this.session.file();
        return file ? textDetails(file, extensionOf(this.item()) === 'tsv' ? 'TSV' : 'CSV') : '';
    });

    constructor() {
        const abort = new AbortController();
        inject(DestroyRef).onDestroy(() => {
            abort.abort();
            clearTimeout(this.parseLater);
            this.grid.dispose();
            this.virtual.destroy();
            this.sourceEditor()?.destroy();
        });
        effect(() => {
            const item = this.item();
            untracked(() => void this.load(item, abort.signal));
        });
        // As many rows as shown; the table follows its scroll once it is in the page.
        effect(() => {
            const count = this.grid.order().length;
            const ready = this.state() === 'ready';
            untracked(() => {
                this.virtual.setCount(count);
                if (ready) this.virtual.mount();
            });
        });
        // The source's editor, once it is shown, and the code preferences on it.
        effect(() => {
            const ready = this.state() === 'ready';
            const mode = this.mode();
            const { wrap, lineNumbers } = this.own();
            untracked(() => {
                if (ready && mode !== 'table') this.editor()?.configure({ wrap, lineNumbers });
            });
        });
        // Editing needs the source: beside the table, when only the table was shown.
        effect(() => {
            if (this.session.editing() && untracked(this.mode) === 'table') untracked(() => this.mode.set('split'));
        });
        // The table follows the source as it is typed, once typing pauses.
        effect(() => {
            if (!this.session.revision()) return;
            clearTimeout(this.parseLater);
            this.parseLater = setTimeout(() => {
                // The source as typed; read again (changed elsewhere) without the source shown: the file's.
                const text = this.sourceEditor()?.text() ?? this.session.file()?.text;
                if (text !== undefined) this.grid.text.set(text);
            }, PARSE_DELAY_MS);
        });
        // The font, size or spacing: the editor and the rows measured again.
        effect(() => {
            this.style();
            this.reading.linkFonts('code');
            untracked(() => {
                this.sourceEditor()?.remeasure();
                setTimeout(() => this.virtual.setRowHeight(this.head()?.nativeElement.offsetHeight ?? 0));
            });
        });
    }

    protected problemLine(problem: { record: number; message: string }): string {
        return problemLine(problem, this.grid.problems().length - 1);
    }

    protected setMode(mode: CsvMode): void {
        this.mode.set(mode);
        writePreference(CSV_MODE_KEY, mode);
        if (mode !== 'table' && this.state() === 'ready') this.editor();
    }

    protected toggleLineNumbers(): void {
        this.reading.update('code', { lineNumbers: !this.own().lineNumbers });
    }

    protected select(record: number, column: number): void {
        this.grid.selected.set({ record, column });
        this.scroller()?.nativeElement.focus({ preventScroll: true });
    }

    protected onFilterKeydown(event: KeyboardEvent): void {
        if (event.key === 'Escape' && this.grid.query()) {
            event.preventDefault();
            event.stopPropagation();
            this.grid.setQuery('');
        } else if (event.key === 'Enter' || event.key === 'ArrowDown') {
            event.preventDefault();
            this.scroller()?.nativeElement.focus();
            const first = this.grid.order()[0];
            if (!this.grid.selected() && first !== undefined) this.grid.selected.set({ record: first, column: 0 });
        }
    }

    protected async copyCell(): Promise<void> {
        const value = this.grid.selectedValue();
        if (!value) return;
        await copyText(value.text);
        this.toasts.show(csvTexts.cellCopied(value.row, value.column));
    }

    /** Arrows move between cells, Home / End to the row's ends (with Ctrl, the table's), Page Up / Down by a screen. */
    protected onTableKeydown(event: KeyboardEvent): void {
        const order = this.grid.order();
        const columns = this.grid.columns().length;
        if (!order.length || !columns || event.altKey) return;
        const ctrl = event.ctrlKey || event.metaKey;
        if (ctrl && event.key.toLowerCase() === 'c') {
            if (this.grid.selectedValue() && !window.getSelection()?.toString()) {
                event.preventDefault();
                void this.copyCell();
            }
            return;
        }
        const current = this.grid.selected();
        const from = current ? { row: Math.max(0, order.indexOf(current.record)), column: current.column } : null;
        const to = movedCell(event.key, ctrl, from, { rows: order.length, columns, page: this.pageRows() });
        if (!to) return;
        event.preventDefault();
        this.selectCell(order[to.row], to);
    }

    /** Ctrl+= / Ctrl+− / Ctrl+0 inside the view: the text's size, rather than the whole page's zoom. */
    protected onKeydown(event: KeyboardEvent): void {
        const step = textSizeStep(event);
        if (step === null) return;
        event.preventDefault();
        this.reading.changeSize('code', step);
    }

    /** Ctrl+F filters the table when only it is shown, finds in the source otherwise; Ctrl+Alt+G goes to a line. */
    protected onWindowKeydown(event: KeyboardEvent): void {
        if (this.session.handleKey(event)) return;
        if (event.defaultPrevented || this.state() !== 'ready' || !(event.ctrlKey || event.metaKey) || event.shiftKey)
            return;
        const key = event.key.toLowerCase();
        const editor = this.sourceEditor();
        if (key === 'f' && !event.altKey) {
            event.preventDefault();
            if (this.mode() === 'table' || !editor) {
                this.filterBox()?.nativeElement.focus();
                this.filterBox()?.nativeElement.select();
            } else editor.find();
        } else if (key === 'g' && event.altKey && editor && this.mode() !== 'table') {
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
        this.grid.delimiter.set(delimiterFor(extensionOf(item)));
        this.grid.text.set(file.text);
        this.state.set('ready');
        if (this.mode() !== 'table') this.editor();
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
            name: this.item().name,
            wrap,
            lineNumbers,
            ...this.session.editorOptions(),
        });
        this.session.setEditor(created);
        this.sourceEditor.set(created);
        return created;
    }

    /** The rows a page key moves by: a screen less one, at least one. */
    private pageRows(): number {
        const height = this.scroller()?.nativeElement.clientHeight ?? 0;
        return Math.max(1, Math.floor(height / this.virtual.height) - 1);
    }

    /** Selects the cell of `record` at `place` (its row shown, its column), scrolled into view. */
    private selectCell(record: number, { row, column }: CellPlace): void {
        this.grid.selected.set({ record, column });
        this.virtual.scrollTo(row);
        setTimeout(() => {
            const cell = this.scroller()?.nativeElement.querySelector(
                `[data-record="${record}"] [data-column="${column}"]`,
            );
            cell?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
        });
    }
}

function readMode(): CsvMode {
    const stored = readPreference(CSV_MODE_KEY);
    return stored === 'source' || stored === 'split' ? stored : 'table';
}
