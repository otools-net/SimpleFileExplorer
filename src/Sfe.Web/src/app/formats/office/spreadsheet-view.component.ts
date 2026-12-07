import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    inject,
    input,
    signal,
    untracked,
} from '@angular/core';
import { formatSize } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { FILE_SOURCE } from '../file-source';
import { FileFormat } from '../formats';
import { readWorkbook, ShownSheet, ShownWorkbook } from './spreadsheet-sheets';
import { leftOutText } from './spreadsheet-texts';

/** The largest spreadsheet shown: a bigger one is downloaded instead (it is read whole in the browser). */
export const MAX_SPREADSHEET_BYTES = 20 * 1024 * 1024;

/**
 * A spreadsheet (agents/docs/features/office-previews.md): its sheets as tables of the values its program saved, read
 * in the browser by SheetJS CE (vendor/sheetjs, in a chunk of its own), bounded (`spreadsheet-sheets.ts`). Read only.
 */
@Component({
    selector: 'sfe-spreadsheet-view',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view spreadsheet-view',
        // The wheel and arrow keys scroll the document: they don't step through the files.
        'data-owns-keys': '',
    },
    templateUrl: './spreadsheet-view.component.html',
    styleUrl: './spreadsheet-view.component.css',
})
export class SpreadsheetViewComponent {
    private readonly source = inject(FILE_SOURCE);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: spreadsheets are only read. */
    readonly edit = input(false);

    protected readonly state = signal<'loading' | 'ready' | 'large' | 'locked' | 'error'>('loading');
    protected readonly largeText = signal('');
    protected readonly workbook = signal<ShownWorkbook | null>(null);
    protected readonly selected = signal(0);
    protected readonly sheet = computed<ShownSheet | null>(() => this.workbook()?.sheets[this.selected()] ?? null);
    /** What of the sheet (and of the workbook) isn't shown, said in a sentence; empty when all is. */
    protected readonly leftOut = computed(() => leftOutText(this.sheet(), this.workbook()?.sheetsLeft ?? 0));
    private requests: AbortController | null = null;

    constructor() {
        effect(() => {
            const item = this.item();
            untracked(() => void this.show(item));
        });
        inject(DestroyRef).onDestroy(() => this.requests?.abort());
    }

    protected select(index: number): void {
        this.selected.set(index);
    }

    private async show(item: LibraryItem): Promise<void> {
        this.requests?.abort();
        const requests = (this.requests = new AbortController());
        this.state.set('loading');
        this.workbook.set(null);
        this.selected.set(0);
        if ((item.size ?? 0) > MAX_SPREADSHEET_BYTES) {
            this.largeText.set(
                $localize`This spreadsheet is larger than ${formatSize(MAX_SPREADSHEET_BYTES)}:size:, so SFE doesn't \
show it here. Download it to open it in its program.`,
            );
            this.state.set('large');
            return;
        }
        try {
            const workbook = await this.read(item, requests.signal);
            if (requests.signal.aborted) return;
            this.workbook.set(workbook);
            this.state.set('ready');
        } catch (error) {
            if (requests.signal.aborted) return;
            this.state.set(/password/i.test(String(error)) ? 'locked' : 'error');
        }
    }

    /** The file's sheets as shown, read by SheetJS. */
    private async read(item: LibraryItem, signal: AbortSignal): Promise<ShownWorkbook> {
        const [response, xlsx] = await Promise.all([
            fetch(this.source.original(item), { signal, credentials: 'same-origin' }),
            import('xlsx'),
        ]);
        if (!response.ok) throw new Error(String(response.status));
        const data = await response.arrayBuffer();
        if (data.byteLength > MAX_SPREADSHEET_BYTES) throw new Error('too large');
        return readWorkbook(xlsx, data);
    }
}
