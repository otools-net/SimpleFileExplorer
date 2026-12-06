import { NgComponentOutlet } from '@angular/common';
import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    ElementRef,
    inject,
    Injector,
    input,
    output,
    signal,
    viewChild,
} from '@angular/core';
import { PinchGesture } from '@use-gesture/vanilla';
import { formatSize, joinParts } from '../core/format';
import { LibraryItem } from '../core/models/models';
import { Rights } from '../core/rights';
import { FILE_SOURCE } from '../formats/file-source';
import { FILE_VIEW_HOST, FileViewHost } from '../formats/formats';
import { FormatViewLoader } from '../library/viewer/format-view-loader';
import { PictureZoom } from '../library/viewer/picture-zoom';
import { OWNS_KEYS, StageGestures } from '../library/viewer/viewer-gestures';
import { AudioPlayerComponent } from '../player/audio-player.component';
import { VideoPlayerComponent } from '../player/video-player.component';
import { IconComponent } from '../shared/icon.component';
import { guestFormatOf, sharedFileSource, SharedFiles } from './share-file-source';
import { shareTexts } from './share-texts';

/**
 * The guests' viewer of a share's files: pictures (actual size, two fingers, dragged), videos and audio in the app's
 * players, and the documents whose format views read a shared file (`sharedFileSource`). Previous / next through the
 * files listed (keys, swipes, the wheel), and a download when the share gives one. Not the app's viewer, which is
 * bound to the listing, tags, menus and the library's routes.
 */
@Component({
    selector: 'sfe-share-viewer',
    imports: [NgComponentOutlet, IconComponent, VideoPlayerComponent, AudioPlayerComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(window:resize)': 'onResize()' },
    templateUrl: './share-viewer.component.html',
})
export class ShareViewerComponent {
    private readonly injector = inject(Injector);
    private readonly destroyRef = inject(DestroyRef);

    readonly files = input.required<SharedFiles>();
    /** The files listed, in their order (those without a viewer are stepped over). */
    readonly items = input.required<LibraryItem[]>();
    /** The last file listed is shown and more are to come: the page loads its next page. */
    readonly wantsMore = output<void>();
    /** A download started (the page reads the downloads left again). */
    readonly downloaded = output<void>();

    private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
    private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
    private readonly picture = viewChild<ElementRef<HTMLImageElement>>('picture');

    protected readonly shown = signal<LibraryItem | null>(null);
    protected readonly unsupported = signal(false);
    protected readonly texts = shareTexts;
    /** Each try at loading the file shown: after the pass was renewed, it is shown again on new elements. */
    private readonly attempt = signal(0);
    /** The pass the file shown was asked with, and whether it was asked again already. */
    private askedWith = 0;
    private askedAgain = false;

    protected readonly format = computed(() => {
        const item = this.shown();
        return item ? guestFormatOf(item) : null;
    });
    protected readonly builtin = computed(() => {
        const view = this.format()?.view;
        return view && 'builtin' in view ? view.builtin : null;
    });
    /** The file on the stage as a list of one, so that each file (and each try at it) gets elements of its own. */
    protected readonly shownItem = computed(() => {
        this.attempt();
        const item = this.shown();
        return item ? [{ ...item }] : [];
    });
    private readonly viewable = computed(() =>
        this.items().filter((item) => guestFormatOf(item) !== null),
    );
    private readonly index = computed(() => this.viewable().findIndex((item) => item.path === this.shown()?.path));
    protected readonly meta = computed(() => {
        const item = this.shown();
        const count = this.viewable().length;
        const index = this.index();
        return joinParts([index >= 0 && count > 1 ? `${index + 1} / ${count}` : null, formatSize(item?.size)]);
    });
    protected readonly hasPrevious = computed(() => this.index() > 0);
    protected readonly hasNext = computed(() => this.index() >= 0 && this.index() < this.viewable().length - 1);
    protected readonly fileUrl = computed(() => {
        const item = this.shown();
        return item ? this.files().api.raw(this.files().id(), item.path) : '';
    });
    protected readonly posterUrl = computed(() => {
        const item = this.shown();
        return item ? this.files().api.thumbnail(this.files().id(), item.path) : null;
    });
    protected readonly downloadUrl = computed(() => {
        const item = this.shown();
        if (!item || !this.files().canDownload()) return null;
        return this.files().api.raw(this.files().id(), item.path, true);
    });

    private readonly views = new FormatViewLoader(() => this.format());
    protected readonly viewComponent = this.views.component;
    protected readonly viewFailed = this.views.failed;
    /** What a format view may do: read the file, and save it when the share allows downloads. */
    private readonly host: FileViewHost = {
        place: 'viewer',
        can: (right) => right === Rights.viewFiles || (right === Rights.download && this.files().canDownload()),
        open: (item) => void this.open(item),
    };
    protected readonly viewInjector = computed(() => {
        const item = this.shown();
        return Injector.create({
            providers: [
                { provide: FILE_VIEW_HOST, useValue: this.host },
                { provide: FILE_SOURCE, useValue: item ? sharedFileSource(this.files(), item) : null },
            ],
            parent: this.injector,
        });
    });

    private readonly zoom = new PictureZoom({
        picture: () => this.picture()?.nativeElement,
        stage: () => this.stage().nativeElement,
        showsPicture: () => this.builtin() === 'image',
    });
    protected readonly zoomable = this.zoom.zoomable;
    protected readonly zoomed = this.zoom.zoomed;
    protected readonly actualSize = this.zoom.actualSize;
    protected readonly pictureTransform = this.zoom.transform;
    protected readonly dragging = this.zoom.dragging;
    private readonly gestures = new StageGestures({
        go: (step) => this.go(step),
        zoomed: () => this.zoomed(),
        scrollBy: (dx, dy) => this.zoom.scrollBy(dx, dy),
    });

    constructor() {
        afterNextRender(() => {
            const pinch = new PinchGesture(this.stage().nativeElement, (state) => this.zoom.pinch(state), {
                pinchOnWheel: false,
            });
            this.destroyRef.onDestroy(() => pinch.destroy());
        });
    }

    /** Shows `item`; false for a file without a viewer here (the page offers its download instead). */
    open(item: LibraryItem): boolean {
        if (!guestFormatOf(item)) return false;
        const dialog = this.dialog().nativeElement;
        if (!dialog.open) dialog.showModal();
        this.show(item);
        return true;
    }

    protected close(): void {
        this.dialog().nativeElement.close();
    }

    protected onClose(): void {
        this.zoom.reset();
        this.shown.set(null);
    }

    /** The file before (-1) or after (1) the one shown; past the last one listed, the page loads more. */
    protected go(step: -1 | 1): void {
        const target = this.viewable()[this.index() + step];
        if (target && this.index() >= 0) this.show(target);
        if (step === 1 && this.index() >= this.viewable().length - 2) this.wantsMore.emit();
    }

    /** ← → step through the files, Z shows a picture at its actual size; a view that owns its keys keeps them. */
    protected onKeydown(event: KeyboardEvent): void {
        const target = event.target as Element | null;
        if (event.defaultPrevented || target?.closest?.(`${OWNS_KEYS}, input, textarea, .player`)) return;
        if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
            event.preventDefault();
            this.go(event.key === 'ArrowLeft' ? -1 : 1);
        } else if (event.key.toLowerCase() === 'z' && this.builtin() === 'image') {
            event.preventDefault();
            this.zoom.toggle();
        }
    }

    /**
     * The file shown can't be loaded: once, the pass is checked (it ends after 12 hours, and then every file answers
     * 404) and the file asked again when the link opened again; else the browser can't show it.
     */
    protected markUnsupported(): void {
        void this.loadFailed();
    }

    protected markDownloaded(): void {
        this.downloaded.emit();
    }

    protected readonly onResize = (): void => this.zoom.resize();
    protected readonly measure = (): void => this.zoom.measure();
    protected readonly onPicturePointerDown = (event: PointerEvent): void => this.zoom.pointerDown(event);
    protected readonly onPicturePointerMove = (event: PointerEvent): void => this.zoom.pointerMove(event);
    protected readonly onPicturePointerUp = (event: PointerEvent): void => this.zoom.pointerUp(event);
    protected readonly endDrag = (): void => this.zoom.endDrag();
    protected readonly onTouchStart = (event: TouchEvent): void => this.gestures.touchstart(event);
    protected readonly onTouchEnd = (event: TouchEvent): void => this.gestures.touchend(event);
    protected readonly onWheel = (event: WheelEvent): void => this.gestures.wheel(event);

    private async loadFailed(): Promise<void> {
        const item = this.shown();
        if (!this.askedAgain) {
            this.askedAgain = true;
            const files = this.files();
            if (await files.renewed(this.askedWith)) {
                if (this.shown() !== item) return;
                this.askedWith = files.pass();
                this.attempt.update((count) => count + 1);
                return;
            }
        }
        if (this.shown() === item) this.unsupported.set(true);
    }

    private show(item: LibraryItem): void {
        this.zoom.reset();
        this.unsupported.set(false);
        this.askedWith = this.files().pass();
        this.askedAgain = false;
        this.shown.set(item);
        setTimeout(() => this.dialog().nativeElement.focus({ preventScroll: true }));
    }
}
