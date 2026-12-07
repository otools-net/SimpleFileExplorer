import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    Injector,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { formatSize, joinParts } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { MenuEntry } from '../../menus/context-menu';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../../menus/overflow-row';
import { IconComponent } from '../../shared/icon.component';
import { FileFormat } from '../formats';
import { ReadingProgress } from '../reading-progress';
import { readPosition, writePosition } from '../text/positions';
import { ComicGestures } from './comic-gestures';
import { ComicFit, ComicMode, comicViews, pagesToPrefetch, turnOf, viewOf } from './comic-layout';
import { ComicPageSource } from './comic-pages';
import { COMIC_PAGES_KEY, ComicSettings } from './comic-settings';
import { comicTexts } from './comic-texts';

const SAVE_PAGE_MS = 500;

/** A page this much wider than tall is a spread drawn as one picture: it stands alone among two pages. */
const WIDE_RATIO = 1.1;

/** Pictures loaded ahead and kept, at most: the next pages and the one before. */
const KEPT_PREFETCHES = 8;

/**
 * A comic book, or a folder of pictures read as one (agents/docs/features/comic-reader.md): its pages one at a time,
 * two side by side or scrolled, left to right or right to left, as wide or as tall as the window or at their size;
 * the next pages loaded ahead; keys, taps, swipes and the wheel turn them. The account's page is kept as a PDF's.
 */
@Component({
    selector: 'sfe-comic-view',
    imports: [IconComponent, OverflowRowDirective, OverflowItemDirective, OverflowMoreComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view comic-view',
        'data-owns-keys': '',
        '[class.right-to-left]': 'settings.rightToLeft()',
        '(keydown)': 'gestures.keydown($event)',
    },
    templateUrl: './comic-view.component.html',
    styleUrl: './comic-view.component.css',
})
export class ComicViewComponent {
    private readonly injector = inject(Injector);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: comics are only read. */
    readonly edit = input(false);
    private readonly stage = viewChild<ElementRef<HTMLElement>>('stage');

    protected readonly settings = new ComicSettings();
    protected readonly source = new ComicPageSource();
    protected readonly texts = comicTexts;
    /** How far the account reads it, kept on its account as a PDF's pages (watched-and-resume.md). */
    private readonly kept = new ReadingProgress();
    /** The first page of what is shown (from 0). */
    protected readonly page = signal(0);
    /** Width ÷ height of the pages whose picture has loaded. */
    private readonly ratios = signal<ReadonlyMap<number, number>>(new Map());
    private readonly prefetched = new Map<number, HTMLImageElement>();
    private savePage: ReturnType<typeof setTimeout> | undefined;

    protected readonly pages = this.source.pages;
    protected readonly scrolling = computed(() => this.settings.mode() === 'scroll');
    protected readonly views = computed(() =>
        comicViews(this.pages().length, this.settings.mode(), (page) => (this.ratios().get(page) ?? 0) > WIDE_RATIO),
    );
    private readonly viewIndex = computed(() => viewOf(this.views(), this.page()));
    /** The pages shown now, in reading order. */
    protected readonly shown = computed(() => this.views()[this.viewIndex()] ?? []);
    protected readonly firstShown = computed(() => (this.shown()[0] ?? 0) + 1);
    protected readonly lastShown = computed(() => (this.shown()[this.shown().length - 1] ?? 0) + 1);
    protected readonly atStart = computed(() => this.viewIndex() <= 0);
    protected readonly atEnd = computed(() => this.viewIndex() >= this.views().length - 1);

    protected readonly gestures = new ComicGestures({
        rightToLeft: () => this.settings.rightToLeft(),
        scrolling: () => this.scrolling(),
        stage: () => this.stage()?.nativeElement,
        turn: (step) => this.turn(step),
        edge: (last) => this.goTo(last ? this.pages().length : 1),
    });

    /** The toolbar's lists and button in its "⋯" menu, when they don't fit (the pages stay). */
    protected readonly more = {
        mode: (): MenuEntry =>
            this.choices('mode', this.settings.modes, this.settings.mode(), {
                label: (mode) => comicTexts.mode(mode),
                hint: (mode) => comicTexts.modeHint(mode),
                title: comicTexts.layout(comicTexts.mode(this.settings.mode())),
                titleHint: comicTexts.layoutHint(),
                choose: (mode) => this.setMode(mode),
            }),
        fit: (): MenuEntry =>
            this.choices('fit', this.settings.fits, this.settings.fit(), {
                label: (fit) => comicTexts.fit(fit),
                hint: (fit) => comicTexts.fitHint(fit),
                title: comicTexts.size(comicTexts.fit(this.settings.fit())),
                titleHint: comicTexts.sizeHint(),
                choose: (fit) => this.settings.setFit(fit),
            }),
        direction: (): MenuEntry => ({
            id: 'direction',
            label: comicTexts.rightToLeft(),
            icon: 'left',
            title: comicTexts.rightToLeftHint(),
            checked: this.settings.rightToLeft(),
            run: () => this.settings.toggleDirection(),
        }),
    };

    protected readonly details = computed(() => {
        const item = this.item();
        const kind = item.kind === 'directory' ? comicTexts.folder() : comicTexts.comic();
        const count = comicTexts.pageCount(this.pages().length, this.source.loadingMore());
        return joinParts([kind, count, item.size ? formatSize(item.size) : null], '  ·  ');
    });
    protected readonly shownText = computed(() =>
        comicTexts.shown(this.firstShown(), this.lastShown(), this.pages().length),
    );

    constructor() {
        inject(DestroyRef).onDestroy(() => {
            clearTimeout(this.savePage);
            this.prefetched.clear();
        });
        effect(() => {
            const item = this.item();
            untracked(() => void this.open(item));
        });
        // What is shown changed: remembered here, the next pages loaded ahead, the last page makes it read.
        effect(() => {
            const shown = this.shown();
            const views = this.views();
            const view = this.viewIndex();
            untracked(() => this.shownChanged(shown, views, view));
        });
    }

    protected pageUrl(index: number): string {
        return this.pages()[index]?.url ?? '';
    }

    /** The shape a page takes before its picture loads: its own once known, else a usual page's. */
    protected aspect(index: number): string {
        const ratio = this.ratios().get(index);
        return ratio ? `${ratio}` : '2 / 3';
    }

    /** The page's picture has loaded once (its shape is known). */
    protected known(index: number): boolean {
        return this.ratios().has(index);
    }

    protected measured(index: number, event: Event): void {
        const picture = event.target as HTMLImageElement;
        this.remember(index, picture);
    }

    /** The button at the left or the right of the page box: towards that side. */
    protected turnSide(side: 'left' | 'right'): void {
        this.turn(turnOf(side, this.settings.rightToLeft()) as -1 | 1);
    }

    /** Goes to page `number` (from 1), typed or asked; out of range goes to the first or last. */
    protected goTo(number: number | string): void {
        const count = this.pages().length;
        const page = Number(number);
        if (!count || !Number.isFinite(page)) return;
        this.show(Math.min(count, Math.max(1, Math.round(page))) - 1);
    }

    protected setMode(mode: ComicMode): void {
        this.settings.setMode(mode);
        this.reveal();
    }

    protected setFit(fit: ComicFit): void {
        this.settings.setFit(fit);
    }

    /** In the scrolled layout: the page at the top of the stage is the page read. */
    protected onScroll(): void {
        const stage = this.stage()?.nativeElement;
        if (!this.scrolling() || !stage || typeof document.elementFromPoint !== 'function') return;
        const box = stage.getBoundingClientRect();
        const at = document.elementFromPoint(box.left + box.width / 2, box.top + Math.min(48, box.height / 4));
        let page = Number((at as HTMLElement | null)?.closest?.('[data-page]')?.getAttribute('data-page'));
        // Scrolled to the end: the last page is read, however short it is.
        if (stage.scrollTop + stage.clientHeight >= stage.scrollHeight - 2) page = this.pages().length - 1;
        if (Number.isInteger(page) && page >= 0 && page !== this.page()) this.page.set(page);
    }

    private turn(step: -1 | 1): void {
        const view = this.views()[this.viewIndex() + step];
        if (view) this.show(view[0]);
    }

    private show(page: number): void {
        this.page.set(page);
        this.reveal();
    }

    /** Brings the page shown into sight: the top of the stage, or that page among those scrolled. */
    private reveal(): void {
        afterNextRender(
            () => {
                const stage = this.stage()?.nativeElement;
                if (!stage) return;
                if (!this.scrolling()) stage.scrollTo?.({ top: 0, left: 0 });
                else stage.querySelector(`[data-page="${this.page()}"]`)?.scrollIntoView?.({ block: 'start' });
            },
            { injector: this.injector },
        );
    }

    private async open(item: LibraryItem): Promise<void> {
        await this.source.load(item);
        const count = this.pages().length;
        if (!count) return;
        this.page.set(Math.min(count, this.startPage(item)) - 1);
        this.reveal();
        this.kept.follow(item, {
            position: () => this.lastShown(),
            length: () => (this.source.loadingMore() ? null : this.pages().length || null),
            place: () => null,
            start: 2,
        });
        afterNextRender(() => this.stage()?.nativeElement.focus({ preventScroll: true }), { injector: this.injector });
    }

    /** The page opened (from 1): where the account stopped, else where this browser last read it, else the first. */
    private startPage(item: LibraryItem): number {
        const opening = this.kept.opening(item);
        if (opening === false) return 1;
        return opening ? Math.max(1, Math.round(opening.position)) : (readPosition(item.path, COMIC_PAGES_KEY) ?? 1);
    }

    private shownChanged(shown: readonly number[], views: readonly (readonly number[])[], view: number): void {
        if (!shown.length) return;
        const item = this.item();
        const last = shown[shown.length - 1] + 1;
        clearTimeout(this.savePage);
        this.savePage = setTimeout(() => writePosition(item.path, last, COMIC_PAGES_KEY), SAVE_PAGE_MS);
        if (last > 1 && last === this.pages().length && !this.source.loadingMore()) this.kept.reachedEnd();
        if (!this.scrolling()) this.prefetch(pagesToPrefetch(views, view));
    }

    /** Loads the pictures of `pages` ahead (the browser keeps them), and forgets those far behind. */
    private prefetch(pages: readonly number[]): void {
        for (const page of pages) {
            if (this.prefetched.has(page) || !this.pages()[page]) continue;
            const picture = new Image();
            picture.decoding = 'async';
            picture.onload = () => this.remember(page, picture);
            picture.src = this.pages()[page].url;
            this.prefetched.set(page, picture);
        }
        for (const page of [...this.prefetched.keys()].slice(0, Math.max(0, this.prefetched.size - KEPT_PREFETCHES)))
            this.prefetched.delete(page);
    }

    /** A page's picture loaded: its shape is known (two pages side by side leave a wide one alone). */
    private remember(page: number, picture: HTMLImageElement): void {
        if (!picture.naturalWidth || !picture.naturalHeight) return;
        const ratio = Math.round((picture.naturalWidth / picture.naturalHeight) * 1000) / 1000;
        if (this.ratios().get(page) === ratio) return;
        this.ratios.update((ratios) => new Map(ratios).set(page, ratio));
    }

    /** A list of choices as an entry of the "⋯" menu: its name with the choice made, a submenu of the choices. */
    private choices<T extends string>(
        id: string,
        values: readonly T[],
        current: T,
        texts: {
            label: (value: T) => string;
            hint: (value: T) => string;
            title: string;
            titleHint: string;
            choose: (value: T) => void;
        },
    ): MenuEntry {
        return {
            id,
            label: texts.title,
            icon: id === 'mode' ? 'rows' : 'zoom-in',
            title: texts.titleHint,
            disabled: this.source.state() !== 'ready',
            submenu: () =>
                values.map((value) => ({
                    id: `${id}-${value}`,
                    label: texts.label(value),
                    icon: id === 'mode' ? 'rows' : 'zoom-in',
                    title: texts.hint(value),
                    checked: value === current,
                    run: () => texts.choose(value),
                })),
        };
    }
}
