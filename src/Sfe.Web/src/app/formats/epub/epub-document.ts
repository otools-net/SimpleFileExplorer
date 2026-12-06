import { InjectionToken } from '@angular/core';
import { pathToken } from '../../core/paths';
import { API_BASE } from '../../core/api/api.service';

/**
 * How a book is laid out: one page at a time, two side by side (when the window is wide enough), or one long scroll.
 */
export type EpubMode = 'pages' | 'spread' | 'scroll';

/** A heading of the book's table of contents, with its depth (those under it follow it). */
export interface EpubTocItem {
    readonly label: string;
    readonly href: string;
    readonly depth: number;
}

/** Where the reader is: a CFI (the book's own address of a place), the chapter, how far (0–1, once counted). */
export interface EpubPlace {
    readonly cfi: string;
    readonly href: string;
    readonly percentage: number | null;
    /**
     * How far (0–1): the percentage once counted, else guessed from the chapter and the page shown in it (each
     * chapter counted as long as the others).
     */
    readonly fraction: number;
    readonly atStart: boolean;
    readonly atEnd: boolean;
}

/** The reading preferences as the book's pages take them (values, not the app's CSS variables: pages are frames). */
export interface EpubStyle {
    readonly fontFamily: string;
    /** CSS pixels. */
    readonly fontSize: number;
    readonly lineHeight: number;
    readonly color: string;
    readonly background: string;
    readonly link: string;
    /** The book's own colours give way to these (dark and sepia themes). */
    readonly forceColors: boolean;
    /** `reader-fonts.css` (absolute), when the font is one of the bundled ones. */
    readonly fontsUrl: string | null;
}

export interface EpubEvents {
    relocated(place: EpubPlace): void;
    /** A key pressed inside the book's pages (frames: the view doesn't hear them otherwise). */
    key(event: KeyboardEvent): void;
    /** A horizontal swipe on the pages: 1 forward, -1 back. */
    swipe(direction: 1 | -1): void;
}

export interface EpubHandle {
    readonly title: string | null;
    readonly author: string | null;
    readonly toc: readonly EpubTocItem[];
    next(): void;
    prev(): void;
    display(target: string): void;
    /** Lays the book out again in `mode`, at the same place. */
    setMode(mode: EpubMode): Promise<void>;
    setStyle(style: EpubStyle): void;
    /** Scrolls (scroll mode) by `pixels`, or a screen when `pages` (1 or -1). */
    scrollBy(pixels: number, pages?: boolean): void;
    resize(): void;
    destroy(): void;
}

export interface EpubOptions {
    readonly mode: EpubMode;
    /** The CFI to open at (the place read last), null for the start. */
    readonly start: string | null;
    readonly style: EpubStyle;
}

export type EpubLoader = (
    stage: HTMLElement,
    url: string,
    options: EpubOptions,
    events: EpubEvents,
) => Promise<EpubHandle>;

/** How the view opens a book: epub.js (`openEpub`), a fake in the specs (jsdom lays nothing out). */
export const EPUB_LOADER = new InjectionToken<EpubLoader>('EPUB_LOADER', {
    providedIn: 'root',
    factory: () => openEpub,
});

/** The book's path as one URL segment, as the server reads it (`EpubEntries.Token`). */
export const bookToken = pathToken;

/** The address of the book's files, served one by one by the app (`api/v1/files/epub/{token}/`). */
export function bookUrl(path: string): string {
    return new URL(`${API_BASE}files/epub/${bookToken(path)}/`, document.baseURI).href;
}

const SWIPE_PIXELS = 50;

/** The stylesheet rules the reading preferences give the book's pages. */
function rulesOf(style: EpubStyle): Record<string, Record<string, string>> {
    const rules: Record<string, Record<string, string>> = {
        'html, body': { background: `${style.background} !important` },
        body: {
            color: `${style.color} !important`,
            'font-family': `${style.fontFamily} !important`,
            'font-size': `${style.fontSize}px !important`,
            'line-height': `${style.lineHeight} !important`,
        },
        // The reader's font and spacing in the text, as e-readers do; headings keep their size.
        'p, li, dd, dt, blockquote, td, th, span, div': {
            'font-family': 'inherit !important',
            'line-height': 'inherit !important',
        },
        img: { 'max-width': '100% !important', height: 'auto !important' },
    };
    if (style.forceColors) {
        rules['body *'] = {
            color: 'inherit !important',
            'background-color': 'transparent !important',
            'border-color': 'currentColor !important',
        };
        rules['a, a *'] = { color: `${style.link} !important` };
    }
    return rules;
}

/**
 * Opens the book at `url` (a folder: its files are served by the app) with epub.js (`@likecoin/epub-ts`,
 * agents/docs/features/epub-reader.md): chapters in frames sandboxed without scripts, under the app's own policy.
 */
export async function openEpub(
    stage: HTMLElement,
    url: string,
    options: EpubOptions,
    events: EpubEvents,
): Promise<EpubHandle> {
    const { default: ePub } = await import('@likecoin/epub-ts');
    const book = ePub(url);
    await book.opened;
    const [metadata, navigation] = await Promise.all([
        book.loaded.metadata.catch(() => null),
        book.loaded.navigation.catch(() => null),
    ]);
    const reader = new EpubReader(book, stage, options, events, {
        title: metadata?.title?.trim() || null,
        author: metadata?.creator?.trim() || null,
        toc: tocOf(navigation?.toc ?? [], 0, []),
    });
    await reader.open();
    return reader;
}

type Book = ReturnType<(typeof import('@likecoin/epub-ts'))['default']>;
type Rendition = ReturnType<Book['renderTo']>;
type Location = NonNullable<ReturnType<Rendition['currentLocation']>>;
/** A chapter's document, as the rendition's hooks give it. */
interface Contents {
    document: Document;
    addStylesheet(src: string, key?: string): Promise<boolean>;
}

/** The table of contents as one list, each heading with its depth. */
function tocOf(
    items: readonly { label: string; href: string; subitems?: unknown[] }[],
    depth: number,
    into: EpubTocItem[],
): EpubTocItem[] {
    for (const item of items) {
        into.push({ label: item.label.trim(), href: item.href, depth });
        tocOf((item.subitems ?? []) as typeof items, depth + 1, into);
    }
    return into;
}

/** The rendition's options of each layout. */
function layoutOf(layout: EpubMode) {
    return layout === 'scroll'
        ? { flow: 'scrolled', manager: 'continuous' }
        : layout === 'spread'
          ? { flow: 'paginated', spread: 'auto', minSpreadWidth: 800 }
          : { flow: 'paginated', spread: 'none' };
}

/** An open book: its rendition (made again for another layout), the reading style and how far through it is. */
class EpubReader implements EpubHandle {
    readonly title: string | null;
    readonly author: string | null;
    readonly toc: readonly EpubTocItem[];
    private style: EpubStyle;
    private mode: EpubMode;
    /** How far through the book is known (every chapter read). */
    private located = false;
    private rendition: Rendition;

    constructor(
        private readonly book: Book,
        private readonly stage: HTMLElement,
        private readonly options: EpubOptions,
        private readonly events: EpubEvents,
        about: Pick<EpubHandle, 'title' | 'author' | 'toc'>,
    ) {
        ({ title: this.title, author: this.author, toc: this.toc } = about);
        this.style = options.style;
        this.mode = options.mode;
        this.rendition = this.make(this.mode);
    }

    /** Shows the place read last (else the start), then counts the book's places in the background. */
    async open(): Promise<void> {
        const rendition = this.rendition;
        await rendition.display(this.options.start ?? undefined).catch(() => rendition.display());
        // How far through the book: counted once every chapter has been read (in the background).
        void this.book.locations.generate(1600).then(
            () => {
                this.located = true;
                const location = this.rendition.currentLocation();
                if (location?.start) this.events.relocated(this.placeOf(location));
            },
            () => undefined,
        );
    }

    next(): void {
        void this.rendition.next();
    }

    prev(): void {
        void this.rendition.prev();
    }

    display(target: string): void {
        void this.rendition.display(target);
    }

    async setMode(layout: EpubMode): Promise<void> {
        if (layout === this.mode) return;
        const place = this.rendition.currentLocation()?.start?.cfi;
        this.rendition.destroy();
        this.mode = layout;
        this.rendition = this.make(layout);
        await this.rendition.display(place);
    }

    setStyle(next: EpubStyle): void {
        this.style = next;
        this.rendition.themes.register({ sfe: rulesOf(this.style) });
        this.rendition.themes.select('sfe');
        for (const contents of this.rendition.getContents()) this.linkFonts(contents);
    }

    scrollBy(pixels: number, pages = false): void {
        const container = this.rendition.manager?.container;
        container?.scrollBy({ top: pages ? pixels * container.clientHeight * 0.9 : pixels });
    }

    resize(): void {
        if (!this.stage.clientWidth || !this.stage.clientHeight) return;
        const rendition = this.rendition;
        const place = rendition.currentLocation()?.start?.cfi ?? this.options.start ?? undefined;
        rendition.resize();
        // epub.js clears its pages on a new size and shows them again only once it knows where it is: a resize
        // before that (the loading message going away, a phone's bar) left the book blank (e2e documents.spec.ts).
        if (!rendition.getContents().length) void rendition.display(place).catch(() => rendition.display());
    }

    destroy(): void {
        this.rendition.destroy();
        this.book.destroy();
    }

    private placeOf(location: Location): EpubPlace {
        const percentage = this.located ? this.book.locations.percentageFromCfi(location.start.cfi) : null;
        const { index, displayed } = location.start;
        const chapters = Math.max(1, this.book.spine.length);
        const inChapter = displayed?.total ? (displayed.page - 1) / displayed.total : 0;
        return {
            cfi: location.start.cfi,
            href: location.start.href,
            percentage,
            fraction: percentage ?? Math.min(1, ((index ?? 0) + inChapter) / chapters),
            atStart: !!location.atStart,
            atEnd: !!location.atEnd,
        };
    }

    /** The bundled fonts' stylesheet in a chapter, once. */
    private linkFonts(contents: Contents): void {
        const fontsUrl = this.style.fontsUrl;
        if (!fontsUrl || contents.document.querySelector('link[data-reader-fonts]')) return;
        void contents
            .addStylesheet(fontsUrl, 'reader-fonts')
            .then(() =>
                contents.document
                    .querySelector(`link[href="${CSS.escape(fontsUrl)}"]`)
                    ?.setAttribute('data-reader-fonts', ''),
            );
    }

    /** A rendition of the book in `layout`, with the reading style, telling the view where it is and its keys. */
    private make(layout: EpubMode): Rendition {
        const rendition = this.book.renderTo(this.stage, {
            width: '100%',
            height: '100%',
            allowScriptedContent: false,
            ...layoutOf(layout),
        });
        rendition.hooks.content.register((contents: Contents) => this.linkFonts(contents));
        rendition.themes.register({ sfe: rulesOf(this.style) });
        rendition.themes.select('sfe');
        rendition.on('relocated', (location: Location) => this.events.relocated(this.placeOf(location)));
        rendition.on('keydown', (event: KeyboardEvent) => this.events.key(event));
        this.listenToSwipes(rendition);
        return rendition;
    }

    /** A horizontal swipe on the pages turns one. */
    private listenToSwipes(rendition: Rendition): void {
        let touch: { x: number; y: number } | null = null;
        rendition.on('touchstart', (event: TouchEvent) => {
            touch = event.touches.length === 1 ? { x: event.touches[0].screenX, y: event.touches[0].screenY } : null;
        });
        rendition.on('touchend', (event: TouchEvent) => {
            const end = event.changedTouches[0];
            if (
                touch &&
                end &&
                Math.abs(end.screenX - touch.x) > SWIPE_PIXELS &&
                Math.abs(end.screenX - touch.x) > Math.abs(end.screenY - touch.y)
            )
                this.events.swipe(end.screenX < touch.x ? 1 : -1);
            touch = null;
        });
    }
}
