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
    signal,
    viewChild,
} from '@angular/core';
import { PinchGesture } from '@use-gesture/vanilla';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { LibraryItem } from '../../core/models/models';
import { TagSummary } from '../../core/models/tag.models';
import { FILE_VIEW_HOST, FileViewHost, formatOf } from '../../formats/formats';
import { ContextMenuDirective } from '../../menus/context-menu';
import { IconComponent } from '../../shared/icon.component';
import { TagChipComponent } from '../../tags/tag-chip.component';
import { TagMenu } from '../../tags/tag-menu';
import { tagQuery } from '../../tags/tags';
import { TrickplayMarksService } from '../../trickplay/trickplay-marks.service';
import { AudioPlayerComponent } from '../../player/audio-player.component';
import { VideoPlayerComponent } from '../../player/video-player.component';
import { Dialogs, registerDialog } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { FormatViewLoader } from './format-view-loader';
import { useTrickplay } from './player-trickplay';
import { PictureZoom, PinchState, Size } from './picture-zoom';
import { ProgressivePicture } from './progressive-picture';
import { StageGestures } from './viewer-gestures';
import { ViewerKeydown } from './viewer-keydown';
import { ShownFileMenu } from './shown-file-menu';
import { ViewerLinks } from './viewer-links';
import { ViewerFollow } from './viewer-follow';
import { ViewerItemKeys } from './viewer-item-keys';
import { ViewerMenu } from './viewer-menu';
import { popOutVideo, viewerMeta } from './viewer-meta';
import { ViewerSteps } from './viewer-steps';
import { SlideshowComponent } from './slideshow/slideshow.component';
import { ViewerMarksComponent } from '../marks/viewer-marks.component';
import { ViewerSlideshow } from './slideshow/viewer-slideshow';
import { StackPartsComponent } from '../stacks/stack-parts.component';

/**
 * Full-screen preview for the files of the listing that have a viewer (images, videos, audio, and the formats of
 * `formats/formats.ts`, whose components it shows), with keyboard, swipe and wheel navigation;
 * reaching the end loads the next page. Large images show their thumbnail while the original downloads. A video can
 * move to a window of its own (W), where it goes on from the same position. A picture shown smaller than it is can
 * be seen at its actual size (click it, or Z) and dragged around, as browsers do with a big picture on its own.
 */
@Component({
    selector: 'sfe-viewer',
    imports: [
        NgComponentOutlet,
        IconComponent,
        TagChipComponent,
        VideoPlayerComponent,
        AudioPlayerComponent,
        SlideshowComponent,
        ContextMenuDirective,
        ViewerMarksComponent,
        StackPartsComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { '(window:resize)': 'onResize()' },
    templateUrl: './viewer.component.html',
})
export class ViewerComponent {
    private readonly store = inject(ListingStore);
    private readonly dialogs = inject(Dialogs);
    private readonly marks = inject(TrickplayMarksService);
    protected readonly config = inject(ConfigService);
    protected readonly tagMenu = inject(TagMenu);
    private readonly injector = inject(Injector);
    private readonly destroyRef = inject(DestroyRef);
    private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
    private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
    /** By their names, not their classes: a class would bring a deferred part into the first download. */
    private readonly player = viewChild<VideoPlayerComponent>('videoPlayer');
    private readonly audio = viewChild<AudioPlayerComponent>('audioPlayer');
    private readonly picture = viewChild<ElementRef<HTMLImageElement>>('picture');
    private readonly slideshowView = viewChild<SlideshowComponent>('slideshowView');
    private readonly menuButton = viewChild<ElementRef<HTMLElement>>('menuButton');

    protected readonly urls = this.config.urls;

    /**
     * The file shown, by path: a refresh of the listing in place keeps it (with its new tags...), even when the files
     * around it change. `asText`: opened with "Open as text"; `edit`: ready to be changed (a new file).
     */
    private readonly opened = signal<{ item: LibraryItem; asText: boolean; edit: boolean; asArchive?: boolean } | null>(
        null,
    );
    private readonly views = new FormatViewLoader(() => this.format());
    /** The component of the format shown, once loaded. */
    protected readonly viewComponent = this.views.component;
    protected readonly viewFailed = this.views.failed;
    /** What the view shown asks before it is left (unsaved changes). */
    private readonly guards = new Set<() => boolean>();
    private readonly host: FileViewHost = {
        place: 'viewer',
        can: (right) => this.can(right),
        open: (item, options) => this.open(item, { edit: options?.edit }),
        guard: (canLeave) => {
            this.guards.add(canLeave);
            return () => this.guards.delete(canLeave);
        },
    };
    protected readonly viewInjector = Injector.create({
        providers: [{ provide: FILE_VIEW_HOST, useValue: this.host }],
        parent: this.injector,
    });
    protected readonly unsupported = signal(false);
    /** The server's conversion failed too. */
    protected readonly converted = signal(false);

    /** A large image shows its thumbnail, stretched to the stage, until the original has loaded and decoded. */
    private readonly pictures = new ProgressivePicture();
    protected readonly progressive = this.pictures.progressive;
    protected readonly originalReady = this.pictures.originalReady;
    protected readonly thumbnailFailed = this.pictures.thumbnailFailed;

    /** A picture seen at its actual size (a click, Z) or at the size two fingers make, and dragged around. */
    private readonly zoom = new PictureZoom({
        picture: () => this.picture()?.nativeElement,
        stage: () => this.stage().nativeElement,
        // No zoom during a slideshow: a click or a tap pauses it instead.
        showsPicture: () => this.builtin() === 'image' && !this.slideshow.on(),
    });
    protected readonly zoomable = this.zoom.zoomable;
    protected readonly zoomed = this.zoom.zoomed;
    protected readonly actualSize = this.zoom.actualSize;
    protected readonly pictureTransform = this.zoom.transform;
    protected readonly dragging = this.zoom.dragging;

    private readonly gestures = new StageGestures({
        go: (step) => void this.go(step),
        zoomed: () => this.zoomed(),
        scrollBy: (dx, dy) => this.zoom.scrollBy(dx, dy),
    });
    /** What the viewer's own keys do (`runViewerKey`). */
    private readonly keyActions = {
        zoomed: () => this.zoomed(),
        zoomable: () => this.zoomable(),
        zoomOut: () => this.zoomOut(),
        toggleZoom: () => this.zoom.toggle(),
        go: (step: -1 | 1) => void this.go(step),
        playing: () => Boolean(this.player()),
        popOut: () => this.popOut(),
        showing: () => Boolean(this.item()),
        openTags: () => this.openTags(),
        editable: () => this.editable(),
        edit: () => this.edit(),
        toggleSlideshow: () => this.slideshow.toggle(),
    };

    protected readonly editRequested = computed(() => this.opened()?.edit ?? false);
    protected readonly item = computed((): LibraryItem | null => {
        const opened = this.opened();
        return opened ? (this.store.items().find((item) => item.path === opened.item.path) ?? opened.item) : null;
    });
    private readonly steps = new ViewerSteps(this.store, this.item);
    /** Where a video starts: 0, or where it was when the file was renamed while shown. */
    protected readonly resumeAt = signal(0);
    protected readonly index = this.steps.index;
    protected readonly neighbours = this.steps.neighbours;
    protected readonly format = computed(() =>
        formatOf(this.item(), { asText: this.opened()?.asText, asArchive: this.opened()?.asArchive }),
    );
    /** The viewer's own markup for media; null for a format with a component. */
    protected readonly builtin = computed(() => {
        const view = this.format()?.view;
        return view && 'builtin' in view ? view.builtin : null;
    });
    /** The item on the stage, as a list of one (or none) so that each item gets elements of its own. */
    protected readonly shownItem = computed(
        () => {
            const item = this.item();
            return item ? [item] : [];
        },
        { equal: (a, b) => a[0]?.path === b[0]?.path },
    );
    /** The server's conversion of the video shown, one per item (a new one would start the player over). */
    protected readonly videoStream = computed(() => {
        const item = this.shownItem()[0];
        return item?.kind === 'video' ? this.config.videoStream(item.path) : null;
    });
    protected readonly nextDisabled = this.steps.nextDisabled;
    protected readonly meta = computed(() => {
        const item = this.item();
        return item ? viewerMeta(item, this.index(), this.store, this.config) : '';
    });
    private readonly links = new ViewerLinks(this.config, {
        item: this.item,
        format: this.format,
        asArchive: () => this.opened()?.asArchive ?? false,
    });
    protected readonly pictureUrls = this.links.pictureUrls;
    protected readonly raw = this.links.raw;
    protected readonly external = this.links.external;

    /** The picture can be edited (the right, and a server with the editor). */
    private readonly editable = computed(
        () => this.links.editablePicture() && this.can('files.edit') && Boolean(this.config.config()?.editor),
    );

    /** The slideshow over the viewer (P, the menus; `start` for the folder's menu), loaded when it first starts. */
    readonly slideshow = new ViewerSlideshow(this.store, inject(ToastService), {
        item: this.item,
        unsupported: this.unsupported,
        steps: this.steps,
        component: () => this.slideshowView(),
        open: (item) => this.open(item),
        pictureUrls: (item) => this.links.pictureLoads(item),
        stage: () => this.stage().nativeElement,
    });

    /** The menu of the file shown (the ⋮ of the bar, a right click on a picture or a video). */
    private readonly shownMenu = new ShownFileMenu(inject(ViewerMenu), {
        item: this.item,
        builtin: this.builtin,
        player: this.player,
        audio: this.audio,
        button: () => this.menuButton()?.nativeElement,
        zoomed: () => this.zoomed(),
        zoomable: () => this.zoomable(),
        external: this.external,
        fileUrl: this.links.fileUrl,
        zoomIn: () => this.zoomIn(),
        zoomOut: () => this.zoomOut(),
        popOut: () => this.popOut(),
        close: () => this.close(),
        slideshow: this.slideshow.on,
        toggleSlideshow: () => this.slideshow.toggle(),
    });
    protected readonly stageMenu = this.shownMenu.stageTarget;
    protected readonly menuOpen = this.shownMenu.isOpen;
    protected readonly menuEntries = this.shownMenu.entries;
    /** The viewer's keys, the player's, and the listing's on the file shown (Delete, F2, Ctrl+C...). */
    private readonly keydown = new ViewerKeydown({
        dialog: () => this.dialog().nativeElement,
        player: () => this.player() ?? this.audio(),
        item: this.item,
        actions: this.keyActions,
        itemKeys: inject(ViewerItemKeys),
        slideshow: this.slideshow,
    });
    protected readonly onKeydown = (event: KeyboardEvent): void => this.keydown.run(event);

    constructor() {
        registerDialog((dialogs) => dialogs.viewer, this);
        new ViewerFollow(this.store, inject(ToastService), {
            path: computed(() => this.opened()?.item.path ?? null),
            renamed: (item) => this.renamed(item),
            show: (item) => this.show(item),
            close: () => this.dialog().nativeElement.close(),
        });
        // Two fingers zoom a picture (@use-gesture: touch, pointer and Safari's gesture events alike). Not the wheel
        // with Ctrl: the browser's own zoom, as over a video or a document.
        afterNextRender(() => {
            const pinch = new PinchGesture(this.stage().nativeElement, (state) => this.onPinch(state), {
                pinchOnWheel: false,
            });
            this.destroyRef.onDestroy(() => pinch.destroy());
        });
        useTrickplay(this.player, this.item, this.marks, () => this.config.links);
    }

    /**
     * Shows `item` (`asText`: any file, as text; `asArchive`: a container, as an archive; `edit`: ready to be changed).
     * Nothing happens (false) for a file without a viewer, nor when the file shown has changes the person keeps.
     */
    open(item: LibraryItem, options?: { asText?: boolean; asArchive?: boolean; edit?: boolean }): boolean {
        if (!formatOf(item, options)) return false;
        const dialog = this.dialog().nativeElement;
        if (dialog.open && this.item()?.path !== item.path && !this.confirmLeave()) return false;
        if (!dialog.open) dialog.showModal();
        this.show(item, options?.asText ?? false, options?.edit ?? false, options?.asArchive ?? false);
        return true;
    }

    /** Closes the viewer, unless the file shown has changes the person keeps; false then. */
    close(): boolean {
        const dialog = this.dialog().nativeElement;
        if (dialog.open && !this.confirmLeave()) return false;
        dialog.close();
        return true;
    }

    /** The file shown may be left: nothing unsaved in it, or the person agrees to lose it. */
    confirmLeave(): boolean {
        return [...this.guards].every((canLeave) => canLeave());
    }

    protected toggleMenu(): void {
        this.shownMenu.toggle();
    }

    /** The session may use `right` on the item shown (a right of the space that the folder rules let through there). */
    protected can(right: string): boolean {
        return this.store.can(right, this.item());
    }

    /** Esc closes the dialog by itself: not over unsaved changes the person keeps. */
    protected onCancel(event: Event): void {
        if (!this.confirmLeave()) event.preventDefault();
    }

    protected async go(step: number): Promise<void> {
        const target = await this.steps.target(step);
        if (target && this.confirmLeave()) this.show(target);
    }

    /** An audio file ended (Play next on), or the system's buttons skipped: the next or previous audio file. */
    protected async playAudio(step: -1 | 1, ended = false): Promise<void> {
        if (ended && !this.audio()?.playsNext()) return;
        const target = await this.steps.target(step, (item) => item.kind === 'audio');
        if (target && this.confirmLeave()) this.show(target);
    }

    protected onClose(): void {
        this.slideshow.stop();
        this.shownMenu.close();
        this.pictures.stop();
        this.zoom.reset();
        this.opened.set(null);
    }

    /** Once the original is drawn, and when the window changes size: is it shown smaller than it is? */
    protected readonly measure = (): void => this.zoom.measure();
    protected readonly onResize = (): void => this.zoom.resize();
    protected readonly onPicturePointerDown = (event: PointerEvent): void => this.zoom.pointerDown(event);
    protected readonly onPicturePointerMove = (event: PointerEvent): void => this.zoom.pointerMove(event);
    /** A press that didn't move is a click: actual size, or back to fitting the screen. */
    protected readonly onPicturePointerUp = (event: PointerEvent): void => this.zoom.pointerUp(event);
    protected readonly endDrag = (): void => this.zoom.endDrag();

    protected openTags(): void {
        const item = this.item();
        if (item && this.can('tags.view')) this.dialogs.fileTags()?.open(item);
    }

    /** Opens the picture in the editor, over the viewer. */
    protected edit(): void {
        const item = this.item();
        if (item && this.editable()) void this.dialogs.imageEditor()?.open(item);
    }

    protected searchTag(tag: TagSummary): void {
        if (!this.close()) return;
        this.store.navigate({ q: tagQuery(tag) });
    }

    /** Swipes on touch screens and the wheel: the previous or next file (`StageGestures`). */
    protected readonly onTouchStart = (event: TouchEvent): void => this.gestures.touchstart(event);
    protected readonly onTouchEnd = (event: TouchEvent): void => this.gestures.touchend(event);
    protected readonly onWheel = (event: WheelEvent): void => this.gestures.wheel(event);

    /** Shows the picture at its actual size, keeping the point clicked (else the centre) where it is on the screen. */
    private readonly zoomIn = (clientX?: number, clientY?: number): void => this.zoom.zoomIn(clientX, clientY);
    private readonly zoomOut = (): void => this.zoom.zoomOut();

    /** Plays the current video in a window of its own, from where it is now; the viewer closes. */
    private popOut(): void {
        const item = this.item();
        if (!item || item.kind !== 'video') return;
        // A blocked pop-up leaves the video playing here.
        if (popOutVideo(item, this.player()?.currentTime() ?? 0, this.config)) this.close();
    }

    /** The file shown, renamed: shown again under its new path, as it was opened, a video from where it was. */
    private renamed(item: LibraryItem): void {
        const opened = this.opened();
        if (!opened) return;
        const seconds = this.player()?.currentTime() ?? 0;
        this.show(item, opened.asText, opened.edit, opened.asArchive ?? false);
        this.resumeAt.set(seconds);
    }

    private show(item: LibraryItem, asText = false, edit = false, asArchive = false): void {
        this.resumeAt.set(0);
        this.shownMenu.close();
        this.pictures.stop();
        this.zoom.reset();
        this.opened.set({ item, asText, edit, asArchive });
        this.unsupported.set(false);
        this.converted.set(false);
        this.pictures.start(...this.links.progressive(item));
        this.store.reportView(item);
    }

    /** Two fingers on the stage (`PinchGesture`): the picture follows them (`PictureZoom.pinch`). */
    private onPinch(state: PinchState): Size | undefined {
        return this.zoom.pinch(state);
    }
}
