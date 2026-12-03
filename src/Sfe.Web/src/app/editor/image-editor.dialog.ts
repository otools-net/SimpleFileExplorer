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
import { Api, ApiError, editingSession } from '../core/api/api.service';
import { canvasCheck } from '../core/browser/canvas-probe';
import { ConfigService } from '../core/config.service';
import { LibraryItem } from '../core/models/models';
import { EditedImageAccess, isSavedImage } from './editor.models';
import {
    cannotOpenText,
    changedElsewhereQuestion,
    destinationLine,
    discardQuestion,
    notSavedToast,
    overwriteHint,
    savedCopyToast,
    savedOverToast,
    sizeLine,
    zoomText,
} from './editor-texts';
import { EditHistory } from './edit-history';
import { EditorKeyActions, runEditorKey } from './editor-keys';
import { EditorZoom } from './editor-zoom';

import { ToastService } from '../core/feedback/toast.service';
import { BusyDirective, whileBusy } from '../shared/busy.directive';
import { IconComponent } from '../shared/icon.component';
import { registerDialog } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { CropFrameComponent } from './crop-frame.component';
import { CropPanelComponent } from './crop-panel.component';
import { CropTool } from './crop-tool';
import { TurnPanelComponent } from './turn-panel.component';
import { DrawLayerComponent } from './draw-layer.component';
import { DrawOptionsComponent } from './draw-options.component';
import { DrawTool } from './draw-tool';
import { TextLayerComponent } from './text-layer.component';
import { SelectLayerComponent } from './select-layer.component';
import { EditorSelection } from './editor-selection';
import {
    EDITOR_TOOLS,
    EditOperation,
    editedSize,
    encode,
    outputType,
    PICTURE_LOADER,
    renderEdits,
    Size,
    ToolId,
    isShapeTool,
} from './edits';

/**
 * The picture editor, over the viewer: the edits (EDIT_KINDS, one tool each) apply in turn to the original, each one
 * on the result of the ones before; Undo takes the last one back. "Save a copy" encodes the result in the browser and
 * sends it to the server, which saves it as a new file (Administration › Media › Picture editor). "Save" writes it
 * over the original instead, for those who may replace it (as text files: the version opened, the version before in
 * the trash; `api/editor/images/access` says whether). The crop tool shows the picture with a frame to drag (sides,
 * corners, inside to move it, outside to draw a new one), its size and position as numbers, and aspect ratios.
 */
@Component({
    selector: 'sfe-image-editor',
    imports: [
        BusyDirective,
        IconComponent,
        CropFrameComponent,
        CropPanelComponent,
        TurnPanelComponent,
        DrawOptionsComponent,
        DrawLayerComponent,
        TextLayerComponent,
        SelectLayerComponent,
    ],
    host: { '(window:resize)': 'zoom.measure()' },
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './image-editor.dialog.html',
})
export class ImageEditorDialog {
    private readonly api = inject(Api);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly loadPicture = inject(PICTURE_LOADER);
    private readonly destroyRef = inject(DestroyRef);
    private readonly injector = inject(Injector);

    private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
    private readonly canvasHost = viewChild.required<ElementRef<HTMLElement>>('canvasHost');
    private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
    private readonly textLayer = viewChild(TextLayerComponent);

    private readonly canvasReadable = canvasCheck();
    protected readonly tools = EDITOR_TOOLS;
    protected readonly zoomText = zoomText;

    protected readonly item = signal<LibraryItem | null>(null);
    /** The original, decoded; null while loading. */
    protected readonly picture = signal<HTMLImageElement | null>(null);
    protected readonly error = signal<string | null>(null);
    /** The edits applied, in order, and those Undo took back (Redo). */
    protected readonly history = new EditHistory();
    protected readonly operations = this.history.operations;
    /** The size of the picture with the edits applied (what the tools work on). */
    protected readonly size = signal<Size>({ width: 0, height: 0 });
    protected readonly activeTool = signal<ToolId | null>('crop');
    /** The name of the tool in use, for its options bar. */
    protected readonly activeLabel = computed(() => EDITOR_TOOLS.find((tool) => tool.id === this.activeTool())?.label);
    /** The picture's zoom on the stage: it fits at first. */
    protected readonly zoom = new EditorZoom({ stage: () => this.stage().nativeElement, size: () => this.size() });
    /** The drawing tools' colour, width and fill. */
    protected readonly drawTool = new DrawTool();
    /** The shape the tool in use draws; null for the other tools. */
    protected readonly shapeTool = computed(() => {
        const tool = this.activeTool();
        return isShapeTool(tool) ? tool : null;
    });
    /** The select tool: the edit picked, and its changes. */
    protected readonly selection = new EditorSelection({
        history: this.history,
        drawTool: this.drawTool,
        size: () => this.size(),
        render: (hidden) => this.render(hidden),
        useTool: (tool) => this.useTool(tool),
        // The text tool's box exists once the tool is shown.
        editText: (text) => afterNextRender(() => this.textLayer()?.edit(text), { injector: this.injector }),
    });
    /** The crop frame, its ratio and its numbers. */
    protected readonly cropTool = new CropTool({ size: () => this.size(), active: () => this.activeTool() === 'crop' });
    protected readonly saving = signal(false);
    /** The version opened and whether this account may save over it (null: not known, or not allowed). */
    protected readonly access = signal<EditedImageAccess | null>(null);
    /** The picture with the edits applied, shown on the stage. */
    private result: HTMLCanvasElement | null = null;
    /** The editing session of the picture opened: its first save over it keeps the version before in the trash. */
    private session = '';
    /** Loads of pictures opened before the current one are dropped. */
    private generation = 0;

    /** What the editor's keys run (`runEditorKey`). */
    private readonly keyActions: EditorKeyActions = {
        ready: () => Boolean(this.picture()),
        save: (copy) => void (this.canOverwrite() && !copy ? this.saveOver() : this.save()),
        undo: () => this.undo(),
        redo: () => this.redo(),
        pendingCrop: () => this.pendingCrop(),
        applyCrop: () => this.applyCrop(),
        canFlipAspect: () => this.activeTool() === 'crop' && Boolean(this.cropTool.flipped()),
        flipAspect: () => this.cropTool.flipAspect(),
        zoomIn: () => this.zoom.zoomIn(),
        zoomOut: () => this.zoom.zoomOut(),
        fit: () => this.zoom.fit(),
        useTool: (tool) => this.useTool(tool),
        deleteSelected: () => this.activeTool() === 'select' && this.selection.delete(),
    };
    /** The crop frame leaves part of the picture out: Save applies it first. */
    protected readonly pendingCrop = this.cropTool.pending;
    protected readonly dirty = computed(() => this.operations().length > 0 || this.pendingCrop());
    protected readonly subtitle = computed(() => {
        const picture = this.picture();
        if (!picture) return '';
        const original = { width: picture.naturalWidth, height: picture.naturalHeight };
        const edited = this.pendingCrop() ? this.cropTool.crop() : this.size();
        return sizeLine(original, this.dirty() ? edited : null);
    });
    protected readonly canOverwrite = computed(() => this.access()?.overwrite === true);
    protected readonly overwriteHint = computed(() => overwriteHint(this.access()?.permanent === true));
    protected readonly destination = computed(() =>
        destinationLine(
            this.config.config()?.editor?.outputFolder || null,
            this.canOverwrite(),
            this.access()?.permanent === true,
        ),
    );

    constructor() {
        registerDialog((dialogs) => dialogs.imageEditor, this);
        // Two fingers zoom the picture (as in the viewer); the wheel with Ctrl too (`onWheel`).
        afterNextRender(() => {
            const stop = this.zoom.followPinch(this.stage().nativeElement, () => Boolean(this.picture()));
            this.destroyRef.onDestroy(stop);
        });
    }

    /** Opens the editor on a picture of the listing (its original, from this server). */
    async open(item: LibraryItem): Promise<void> {
        if (!this.canvasReadable()) return; // Save would write a blank picture: not opened (canvas-probe.ts)
        const generation = ++this.generation;
        this.item.set(item);
        this.picture.set(null);
        this.error.set(null);
        this.history.clear();
        this.selection.clear();
        this.zoom.fit();
        this.size.set({ width: 0, height: 0 });
        this.activeTool.set('crop');
        this.cropTool.aspect.set('free');
        this.result = null;
        this.access.set(null);
        this.session = editingSession();
        this.canvasHost().nativeElement.replaceChildren();
        const dialog = this.dialog().nativeElement;
        if (!dialog.open) dialog.showModal();
        // Without an answer (no right, an older server), Save a copy is all there is.
        this.api.editedImageAccess(item.path).then(
            (access) => {
                if (generation === this.generation) this.access.set(access);
            },
            () => undefined,
        );
        try {
            const picture = await this.loadPicture(this.config.links.original(item.path));
            if (generation !== this.generation) return;
            this.picture.set(picture);
            this.render();
        } catch (error) {
            if (generation === this.generation)
                this.error.set(
                    error instanceof Error && error.name !== 'EncodingError' ? error.message : cannotOpenText(),
                );
        }
    }

    close(): void {
        this.dialog().nativeElement.close();
    }

    /** Closes, after asking when there are unsaved edits. */
    protected requestClose(): void {
        if (this.confirmDiscard()) this.close();
    }

    protected useTool(tool: ToolId): void {
        this.activeTool.set(tool);
        if (tool !== 'select') this.selection.selected.set(null);
        this.cropTool.frameAll();
    }

    /** Back to the picture before the last edit. */
    protected undo(): void {
        this.selection.clear();
        if (this.history.undo()) this.render();
    }

    /** The last edit taken back by Undo, made again. */
    protected redo(): void {
        this.selection.clear();
        if (this.history.redo()) this.render();
    }

    /** Ctrl + wheel zooms the picture; the wheel alone scrolls a zoomed one. */
    protected onWheel(event: WheelEvent): void {
        if (this.picture()) this.zoom.wheel(event);
    }

    /** An edit made at once by a tool's button (rotate, flip): one more step, which Undo takes back. */
    protected addEdit(edit: EditOperation): void {
        if (!this.picture() || this.saving()) return;
        this.history.add(edit);
        this.render();
    }

    protected applyCrop(): void {
        const crop = this.cropTool.operation();
        if (!crop) return;
        this.history.add(crop);
        this.render();
    }

    /** Saves the edited picture as a new file. */
    protected async save(): Promise<void> {
        const item = this.item();
        const result = this.edited();
        if (!item || !result) return;
        try {
            const saved = await whileBusy(this.saving, async () =>
                this.api.saveEditedImage(item.path, await this.encode(item, result)),
            );
            this.history.clear();
            this.close();
            this.toasts.success(savedCopyToast(saved.path, saved, saved.size), { timeout: 8000 });
        } catch (error) {
            this.toasts.error(notSavedToast((error as Error).message));
        }
    }

    /**
     * Saves the edited picture over the original, if it is still the version opened; when it changed meanwhile,
     * asks before saving over it anyway (`force`).
     */
    protected async saveOver(force = false): Promise<void> {
        const item = this.item();
        const access = this.access();
        const result = this.edited();
        if (!item || !access?.overwrite || !result) return;
        try {
            const saved = await whileBusy(this.saving, async () =>
                this.api.saveEditedImageOver(
                    item.path,
                    await this.encode(item, result),
                    this.session,
                    force ? '*' : access.version,
                ),
            );
            if (!isSavedImage(saved)) {
                this.toasts.error(notSavedToast(saved.detail));
                return;
            }
            this.store.applySaved(item.path, {
                size: saved.size,
                modified: saved.modified,
                width: saved.width,
                height: saved.height,
            });
            this.history.clear();
            this.close();
            this.toasts.success(savedOverToast(item.name, saved, saved.size, access.permanent), { timeout: 8000 });
        } catch (error) {
            if (error instanceof ApiError && error.status === 412) {
                if (confirm(changedElsewhereQuestion())) await this.saveOver(true);
            } else this.toasts.error(notSavedToast((error as Error).message));
        }
    }

    protected onKeydown(event: KeyboardEvent): void {
        if (runEditorKey(event, this.keyActions)) event.preventDefault();
        // The listing page's own shortcuts are for the page under the editor.
        event.stopPropagation();
    }

    /** Esc with unsaved edits asks first. */
    protected onCancel(event: Event): void {
        if (!this.confirmDiscard()) event.preventDefault();
    }

    protected onClose(): void {
        ++this.generation;
        this.cropTool.frame.cancel();
        this.picture.set(null);
        this.history.clear();
        this.result = null;
        this.canvasHost().nativeElement.replaceChildren();
    }

    /** The picture to save (a frame left on the stage is applied first); null when there is nothing to save. */
    private edited(): HTMLCanvasElement | null {
        if (!this.item() || !this.result || this.saving()) return null;
        // A text still being typed is placed, a crop frame left on the picture is applied.
        this.textLayer()?.commit();
        this.applyCrop();
        return this.operations().length ? this.result : null;
    }

    private encode(item: LibraryItem, result: HTMLCanvasElement): Promise<Blob> {
        return encode(result, outputType(item.name), this.config.config()?.editor?.quality ?? 92);
    }

    private confirmDiscard(): boolean {
        return !this.dirty() || this.saving() || confirm(discardQuestion());
    }

    /** Draws the original with the edits, puts it on the stage, and frames the whole result. */
    /**
     * Draws the original with the edits (without the one at `hidden`: being dragged or changed) and puts it on the
     * stage. When the picture's size changes, the crop frame is around the whole result and the picture fits again.
     */
    protected render(hidden?: number): void {
        const picture = this.picture();
        if (!picture) return;
        const original = { width: picture.naturalWidth, height: picture.naturalHeight };
        const shown = this.operations().filter((_, index) => index !== hidden);
        try {
            this.result = renderEdits(picture, original, shown);
        } catch (error) {
            this.error.set((error as Error).message);
            return;
        }
        this.canvasHost().nativeElement.replaceChildren(this.result);
        const size = editedSize(original, this.operations());
        const before = this.size();
        if (size.width === before.width && size.height === before.height) return;
        this.size.set(size);
        this.cropTool.frameAll();
        this.zoom.fit();
        this.zoom.measure();
    }
}
