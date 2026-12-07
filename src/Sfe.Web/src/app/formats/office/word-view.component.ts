import {
    ChangeDetectionStrategy,
    Component,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { formatSize } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { FILE_SOURCE } from '../file-source';
import { FileFormat } from '../formats';
import { sanitiseRendered } from './rendered-document';

/** The largest Word document shown: a bigger one is downloaded instead (it is read whole in the browser). */
export const MAX_WORD_BYTES = 50 * 1024 * 1024;

/** How docx-preview renders: pictures as data (nothing fetched), no fonts of the file, no embedded HTML. */
const RENDERING = {
    inWrapper: true,
    breakPages: true,
    ignoreFonts: true,
    useBase64URL: true,
    renderAltChunks: false,
    renderComments: false,
    renderChanges: false,
    experimental: false,
};

/**
 * A Word document (agents/docs/features/office-previews.md): its pages as they read, rendered in the browser by
 * docx-preview (Apache-2.0, in a chunk of its own), made safe before they are shown (`sanitiseRendered`). Read only.
 */
@Component({
    selector: 'sfe-word-view',
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view word-view',
        // The wheel and arrow keys scroll the document: they don't step through the files.
        'data-owns-keys': '',
    },
    template: `
        @switch (state()) {
            @case ('loading') {
                <p class="word-view-note" i18n>Opening the document…</p>
            }
            @case ('large') {
                <p class="word-view-note">{{ largeText() }}</p>
            }
            @case ('error') {
                <p class="word-view-note" i18n>
                    SFE could not show this document. It may be damaged, or saved in a way that SFE doesn't read.
                    Download it to open it in its program.
                </p>
            }
        }
        <div #pages class="word-view-pages" [hidden]="state() !== 'ready'"></div>
    `,
    styles: `
        /* Pages on grey (docx-preview's own), as a word processor shows them, in both themes. */
        :host {
            display: block;
            overflow: auto;
            background: gray;
            color: #000;
            color-scheme: light;
        }
        .word-view-note {
            margin: 2rem auto;
            max-width: 40rem;
            padding: 0 1rem;
        }
    `,
})
export class WordViewComponent {
    private readonly source = inject(FILE_SOURCE);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: Word documents are only read. */
    readonly edit = input(false);

    private readonly pages = viewChild.required<ElementRef<HTMLDivElement>>('pages');
    protected readonly state = signal<'loading' | 'ready' | 'large' | 'error'>('loading');
    protected readonly largeText = signal('');
    private requests: AbortController | null = null;

    constructor() {
        effect(() => {
            const item = this.item();
            untracked(() => void this.show(item));
        });
        inject(DestroyRef).onDestroy(() => this.requests?.abort());
    }

    private async show(item: LibraryItem): Promise<void> {
        this.requests?.abort();
        const requests = (this.requests = new AbortController());
        this.state.set('loading');
        if ((item.size ?? 0) > MAX_WORD_BYTES) {
            this.largeText.set(
                $localize`This document is larger than ${formatSize(MAX_WORD_BYTES)}:size:, so SFE doesn't show it \
here. Download it to open it in its program.`,
            );
            this.state.set('large');
            return;
        }
        try {
            const nodes = await this.render(item, requests.signal);
            if (requests.signal.aborted) return;
            this.pages().nativeElement.replaceChildren(...nodes);
            this.state.set('ready');
        } catch {
            if (!requests.signal.aborted) this.state.set('error');
        }
    }

    /** The document's styles and pages, rendered away from the page and made safe. */
    private async render(item: LibraryItem, signal: AbortSignal): Promise<Element[]> {
        const [response, docx] = await Promise.all([
            fetch(this.source.original(item), { signal, credentials: 'same-origin' }),
            import('docx-preview'),
        ]);
        if (!response.ok) throw new Error(String(response.status));
        const data = await response.blob();
        const styles = document.createElement('div');
        const body = document.createElement('div');
        await docx.renderAsync(data, body, styles, RENDERING);
        sanitiseRendered(styles);
        sanitiseRendered(body);
        return [styles, body];
    }
}
