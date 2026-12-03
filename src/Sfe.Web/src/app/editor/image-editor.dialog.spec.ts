import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { Dialogs } from '../library/dialogs.service';
import { ListingStore } from '../library/listing.store';
import { ViewerComponent } from '../library/viewer/viewer.component';
import {
    ApiMock,
    fakeCanvases,
    fakeConfig,
    item,
    limitedConfig,
    ALL_RIGHTS,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../testing/fakes';
import { PICTURE_LOADER } from './edits';
import { ContextMenuComponent } from '../menus/context-menu';
import { ImageEditorDialog } from './image-editor.dialog';

/** A decoded picture of the given size (jsdom decodes nothing). */
function picture(width: number, height: number): HTMLImageElement {
    const image = document.createElement('img');
    Object.defineProperty(image, 'naturalWidth', { value: width });
    Object.defineProperty(image, 'naturalHeight', { value: height });
    return image;
}

/** A pointer event at a point of the screen (jsdom has no PointerEvent). */
function pointer(type: string, clientX: number, clientY: number): Event {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX, clientY, button: 0 });
    Object.defineProperty(event, 'pointerId', { value: 1 });
    return event;
}

describe('ImageEditorDialog', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<ImageEditorDialog>;
    let element: HTMLElement;
    let drawn: unknown[][];
    let loader: ReturnType<typeof vi.fn>;

    const photo = item('Media/photo.jpg', { kind: 'image' });
    const dialog = () => element.querySelector('dialog')!;
    const button = (label: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('button')].find(
            (b) => b.textContent!.trim() === label || b.getAttribute('aria-label') === label,
        )!;
    const field = (name: string) => element.querySelector<HTMLInputElement>(`input[data-field="${name}"]`)!;
    const frame = () => [field('x'), field('y'), field('width'), field('height')].map((input) => Number(input.value));
    const subtitle = () => element.querySelector('.viewer-title span')!.textContent!.trim();
    const aspectButton = (id: string) =>
        element.querySelector<HTMLButtonElement>(`.aspect-choice[data-aspect="${id}"]`)!;
    const pickAspect = async (id: string) => {
        aspectButton(id).click();
        await settle();
    };
    const setField = async (name: string, value: string) => {
        field(name).value = value;
        field(name).dispatchEvent(new Event('change'));
        await settle();
    };

    async function setUp(config = fakeConfig()): Promise<void> {
        api = mockApi();
        loader = vi.fn(() => Promise.resolve(picture(4000, 3000)));
        TestBed.configureTestingModule({
            providers: testProviders(api, { provide: PICTURE_LOADER, useValue: loader }),
        });
        await loadConfig(api, config);
        drawn = fakeCanvases().drawn;
        fixture = TestBed.createComponent(ImageEditorDialog);
        element = fixture.nativeElement;
        await fixture.whenStable();
    }

    async function open(): Promise<void> {
        await fixture.componentInstance.open(photo);
        await settle();
    }

    afterEach(() => vi.restoreAllMocks());

    it('opens the original from this server, even with a data server, framed whole', async () => {
        await setUp(fakeConfig({ dataServer: 'http://nas/files' }));

        await open();

        expect(dialog().open).toBe(true);
        expect(loader).toHaveBeenCalledWith('api/v1/files/raw/Media/photo.jpg');
        expect(element.querySelector('.editor-canvas canvas')).not.toBeNull();
        expect(subtitle()).toBe('4000 × 3000');
        expect(frame()).toEqual([0, 0, 4000, 3000]);
        expect(button('Save a copy').disabled).toBe(true);
        expect(element.querySelector('.editor-destination')!.textContent).toContain('in “Edited”');
    });

    it('stays closed and says why when canvases cannot be read back (Firefox resistFingerprinting)', async () => {
        await setUp();
        fakeCanvases({ readable: false });

        await open();

        expect(dialog().open).toBe(false);
        expect(loader).not.toHaveBeenCalled();
        expect(api.editedImageAccess).not.toHaveBeenCalled();
        const toast = TestBed.inject(ToastService).toasts().at(-1)!;
        expect(toast.level).toBe('error');
        expect(toast.message).toContain('privacy.resistFingerprinting');
    });

    it('frames by numbers, following the aspect ratio', async () => {
        await setUp();
        await open();

        await pickAspect('1:1');
        expect(frame()).toEqual([500, 0, 3000, 3000]);

        await setField('width', '1000');
        expect(frame()).toEqual([500, 0, 1000, 1000]);

        await setField('x', '9999');
        expect(frame()).toEqual([3000, 0, 1000, 1000]);
        expect(subtitle()).toBe('4000 × 3000 → 1000 × 1000');
        expect(button('Save a copy').disabled).toBe(false);
    });

    it('offers the usual ratios as buttons, one picked at a time', async () => {
        await setUp();
        await open();

        const ids = [...element.querySelectorAll<HTMLButtonElement>('.aspect-choice')].map((b) => b.dataset['aspect']);
        expect(ids).toEqual(
            expect.arrayContaining([
                'free',
                'original',
                '1:1',
                '16:9',
                '9:16',
                '4:3',
                '3:4',
                '3:2',
                '2:3',
                '4:5',
                '21:9',
            ]),
        );
        expect(aspectButton('free').getAttribute('aria-checked')).toBe('true');

        await pickAspect('16:9');
        expect(frame()).toEqual([0, 375, 4000, 2250]);
        expect(aspectButton('16:9').getAttribute('aria-checked')).toBe('true');
        expect(aspectButton('free').getAttribute('aria-checked')).toBe('false');
        expect(aspectButton('9:16').querySelector('.aspect-shape')!.classList).toContain('portrait');

        await pickAspect('original');
        expect(frame()).toEqual([0, 0, 4000, 3000]);
    });

    it('keeps the frame centred and as large as possible when the ratio changes', async () => {
        await setUp();
        await open();
        await pickAspect('1:1');
        await setField('width', '1000');
        await setField('x', '0');

        await pickAspect('2:3');

        // Largest 2:3 frame (2000 × 3000), around the square's centre (500, 1500), moved inside the picture.
        expect(frame()).toEqual([0, 0, 2000, 3000]);
    });

    it('turns the ratio between landscape and portrait, also with X', async () => {
        await setUp();
        await open();
        const flip = () => element.querySelector<HTMLButtonElement>('.aspect-flip')!;
        expect(flip().disabled).toBe(true);

        await pickAspect('16:9');
        expect(flip().textContent!.trim()).toBe('Portrait');
        flip().click();
        await settle();
        expect(aspectButton('9:16').getAttribute('aria-checked')).toBe('true');
        expect(frame()).toEqual([1156, 0, 1688, 3000]);
        expect(flip().textContent!.trim()).toBe('Landscape');

        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: 'x', bubbles: true }));
        await settle();
        expect(aspectButton('16:9').getAttribute('aria-checked')).toBe('true');

        await pickAspect('1:1');
        expect(flip().disabled).toBe(true);
    });

    it('drags a corner in pixels of the picture', async () => {
        await setUp();
        await open();
        const layer = element.querySelector<HTMLElement>('.crop-layer')!;
        vi.spyOn(layer, 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 300,
        } as DOMRect);

        element.querySelector('[data-handle="se"]')!.dispatchEvent(pointer('pointerdown', 400, 300));
        layer.dispatchEvent(pointer('pointermove', 300, 250));
        layer.dispatchEvent(pointer('pointerup', 300, 250));
        await settle();
        expect(frame()).toEqual([0, 0, 3000, 2500]);

        // Outside the frame: a new one, drawn from there.
        layer.dispatchEvent(pointer('pointerdown', 350, 280));
        layer.dispatchEvent(pointer('pointermove', 380, 290));
        layer.dispatchEvent(pointer('pointerup', 380, 290));
        await settle();
        expect(frame()).toEqual([3500, 2800, 300, 100]);
    });

    it('applies a crop, names it on Undo, undoes it and redoes it', async () => {
        await setUp();
        await open();
        expect(button('Undo').disabled).toBe(true);
        expect(button('Redo').disabled).toBe(true);

        await setField('width', '2000');
        button('Apply').click();
        await settle();

        expect(button('Undo').title).toBe('Undo: Crop to 2000 × 3000 (Ctrl+Z).');
        expect(frame()).toEqual([0, 0, 2000, 3000]);
        expect(subtitle()).toBe('4000 × 3000 → 2000 × 3000');
        expect(drawn.at(-1)!.slice(2)).toEqual([0, 0, 2000, 3000, 0, 0, 2000, 3000]);

        button('Undo').click();
        await settle();
        expect(button('Undo').disabled).toBe(true);
        expect(button('Redo').title).toBe('Redo: Crop to 2000 × 3000 (Ctrl+Y).');
        expect(frame()).toEqual([0, 0, 4000, 3000]);

        button('Redo').click();
        await settle();
        expect(subtitle()).toBe('4000 × 3000 → 2000 × 3000');
        expect(button('Redo').disabled).toBe(true);
    });

    it('rotates and flips at once with the rotate tool, each one undone on its own', async () => {
        await setUp();
        await open();

        element.querySelector<HTMLButtonElement>('[data-tool="rotate"]')!.click();
        await settle();
        element.querySelector<HTMLButtonElement>('[data-turn="rotate-right"]')!.click();
        await settle();
        expect(subtitle()).toBe('4000 × 3000 → 3000 × 4000');
        element.querySelector<HTMLButtonElement>('[data-turn="flip-horizontal"]')!.click();
        await settle();
        expect(button('Undo').title).toBe('Undo: Flip horizontally (Ctrl+Z).');

        button('Undo').click();
        await settle();
        expect(button('Undo').title).toBe('Undo: Rotate right (Ctrl+Z).');
        // R picks the tool too; C goes back to the crop, its frame around the turned picture.
        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: 'c', bubbles: true }));
        await settle();
        expect(frame()).toEqual([0, 0, 3000, 4000]);
    });

    it('zooms with its buttons and keys, and fits again with 0', async () => {
        await setUp();
        await open();
        const level = () => element.querySelector('.editor-zoom-level')!.textContent;
        const stage = () => element.querySelector('.editor-stage')!;
        // jsdom lays nothing out: the stage has no size, and the zoom that fits is 100%.
        expect(level()).toBe('100%');
        expect(stage().classList).not.toContain('zoomed');

        button('Zoom in').click();
        await settle();
        expect(level()).toBe('150%');
        expect(stage().classList).toContain('zoomed');
        expect(element.querySelector<HTMLElement>('.editor-picture')!.style.width).toBe('6000px');

        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: '+', bubbles: true }));
        await settle();
        expect(level()).toBe('200%');
        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true }));
        await settle();
        expect(level()).toBe('100%');
        expect(stage().classList).not.toContain('zoomed');
    });

    it('saves the cropped picture as a new file, in the format of the original', async () => {
        await setUp();
        api.saveEditedImage.mockResolvedValue({ path: 'Edited/Media/photo.jpg', width: 1000, height: 800, size: 2048 });
        await open();
        await setField('width', '1000');
        await setField('height', '800');

        button('Save a copy').click();
        await settle(10);

        expect(HTMLCanvasElement.prototype.toBlob).toHaveBeenCalledWith(expect.any(Function), 'image/jpeg', 0.92);
        // A server that doesn't list the places: one place, no question, the server's default.
        expect(api.saveEditedImage).toHaveBeenCalledWith('Media/photo.jpg', expect.any(Blob), undefined);
        const sent = api.saveEditedImage.mock.calls[0][1];
        expect(await sent.text()).toBe('1000x800');
        expect(dialog().open).toBe(false);
        expect(
            TestBed.inject(ToastService)
                .toasts()
                .map((t) => t.message),
        ).toEqual(['Saved as “Edited/Media/photo.jpg” (1000 × 800, 2 KB).']);
    });

    it('saves over the original when the server allows it, from the version opened', async () => {
        await setUp();
        api.editedImageAccess.mockResolvedValue({ version: 'v1', overwrite: true, permanent: false });
        api.saveEditedImageOver.mockResolvedValue({
            path: 'Media/photo.jpg',
            width: 1000,
            height: 3000,
            size: 2048,
            version: 'v2',
            modified: '2026-10-19T10:00:00Z',
            trashId: 7,
        });
        const store = TestBed.inject(ListingStore);
        const applied = vi.spyOn(store, 'applySaved');
        await open();
        await setField('width', '1000');

        expect(button('Save a copy').disabled).toBe(false);
        expect(element.querySelector('.editor-destination')!.textContent).toContain(
            'Save writes over the original, and the version before goes to the trash.',
        );
        button('Save').click();
        await settle(10);

        expect(api.editedImageAccess).toHaveBeenCalledWith('Media/photo.jpg');
        expect(api.saveEditedImageOver).toHaveBeenCalledWith(
            'Media/photo.jpg',
            expect.any(Blob),
            expect.stringMatching(/^[0-9a-f]{32}$/),
            'v1',
        );
        expect(api.saveEditedImage).not.toHaveBeenCalled();
        expect(applied).toHaveBeenCalledWith('Media/photo.jpg', {
            size: 2048,
            modified: '2026-10-19T10:00:00Z',
            width: 1000,
            height: 3000,
        });
        expect(dialog().open).toBe(false);
        expect(
            TestBed.inject(ToastService)
                .toasts()
                .map((t) => t.message),
        ).toEqual(['“photo.jpg” saved (1000 × 3000, 2 KB). The version before is in the trash.']);
    });

    it('asks before saving over a picture changed meanwhile (Ctrl+Shift+S); Ctrl+S saves a copy', async () => {
        await setUp();
        api.editedImageAccess.mockResolvedValue({ version: 'v1', overwrite: true, permanent: false });
        api.saveEditedImageOver.mockRejectedValueOnce(new ApiError(412, 'Changed')).mockResolvedValueOnce({
            path: 'Media/photo.jpg',
            width: 1000,
            height: 3000,
            size: 2048,
            version: 'v3',
            modified: '2026-10-19T10:00:00Z',
            trashId: null,
        });
        const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
        await open();
        await setField('width', '1000');

        dialog().dispatchEvent(
            new KeyboardEvent('keydown', { key: 'S', ctrlKey: true, shiftKey: true, bubbles: true }),
        );
        await settle(10);

        expect(confirm).toHaveBeenCalledWith(
            'The picture was changed elsewhere since the editor opened it. Save over it anyway?',
        );
        expect(api.saveEditedImageOver.mock.calls.map((call) => call[3])).toEqual(['v1', '*']);
        expect(dialog().open).toBe(false);

        await open();
        await setField('width', '1000');
        dialog().dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }));
        await settle(10);
        expect(api.saveEditedImage).toHaveBeenCalledTimes(1);
    });

    it('offers only a copy when the picture may not be saved over', async () => {
        await setUp();
        api.editedImageAccess.mockResolvedValue({ version: 'v1', overwrite: false, permanent: false });
        await open();
        await setField('width', '1000');

        expect(button('Save')).toBeUndefined();
        expect(button('Save a copy').classList).toContain('primary');
        expect(element.querySelector('.editor-destination')!.textContent).toContain(
            'Save a copy makes a new file in “Edited”',
        );
    });

    it('stays open with the edits when the save fails', async () => {
        await setUp();
        api.saveEditedImage.mockRejectedValue(new ApiError(500, 'Disk full'));
        await open();
        await setField('width', '1000');

        button('Save a copy').click();
        await settle(10);

        expect(dialog().open).toBe(true);
        expect(TestBed.inject(ToastService).toasts()[0]).toMatchObject({
            level: 'error',
            message: 'Could not save the picture: Disk full',
        });
        expect(button('Undo').title).toBe('Undo: Crop to 1000 × 3000 (Ctrl+Z).');
    });

    it('asks before closing with unsaved edits', async () => {
        await setUp();
        await open();
        const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
        await setField('width', '1000');

        button('Close').click();
        expect(dialog().open).toBe(true);

        confirm.mockReturnValue(true);
        button('Close').click();
        expect(dialog().open).toBe(false);
        expect(confirm).toHaveBeenCalledTimes(2);
    });

    it('closes without asking when nothing changed', async () => {
        await setUp();
        await open();
        const confirm = vi.spyOn(window, 'confirm');

        button('Close').click();

        expect(dialog().open).toBe(false);
        expect(confirm).not.toHaveBeenCalled();
    });

    it('says when the browser cannot open the picture', async () => {
        await setUp();
        loader.mockRejectedValue(new DOMException('decode failed', 'EncodingError'));

        await open();

        expect(element.querySelector('.viewer-message')!.textContent).toContain(
            "This browser can't open this picture for editing.",
        );
        expect(button('Save a copy').disabled).toBe(true);
    });

    it('applies with Enter, undoes with Ctrl+Z and redoes with Ctrl+Y or Ctrl+Shift+Z', async () => {
        await setUp();
        await open();
        await setField('height', '1500');
        const key = (init: KeyboardEventInit) =>
            dialog().dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, ...init }));

        key({ key: 'Enter' });
        await settle();
        expect(button('Undo').disabled).toBe(false);

        key({ key: 'z', ctrlKey: true });
        await settle();
        expect(button('Undo').disabled).toBe(true);
        key({ key: 'y', ctrlKey: true });
        await settle();
        expect(button('Undo').disabled).toBe(false);
        key({ key: 'z', ctrlKey: true });
        key({ key: 'Z', ctrlKey: true, shiftKey: true });
        await settle();
        expect(subtitle()).toBe('4000 × 3000 → 4000 × 1500');
    });
});

describe('ViewerComponent › Edit', () => {
    let api: ApiMock;

    async function viewer(rights: string[], editor = true) {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, limitedConfig(rights, editor ? {} : { editor: null }));
        TestBed.inject(ListingStore).items.set([
            item('Media/photo.jpg', { kind: 'image' }),
            item('Media/clip.mp4', { kind: 'video' }),
        ]);
        const editorDialog = { open: vi.fn(() => Promise.resolve()) };
        TestBed.inject(Dialogs).imageEditor.set(editorDialog as unknown as ImageEditorDialog);
        TestBed.createComponent(ContextMenuComponent);
        const fixture = TestBed.createComponent(ViewerComponent);
        await fixture.whenStable();
        return { fixture, element: fixture.nativeElement as HTMLElement, editorDialog };
    }

    /** Crop… (the item menu's), in the viewer's ⋮ menu (opened for it). */
    const editButton = async (element: HTMLElement) => {
        const more = element.querySelector<HTMLButtonElement>('button[aria-label="More actions"]');
        if (more && !document.querySelector('.item-menu')) {
            more.click();
            await settle();
        }
        return document.querySelector<HTMLButtonElement>('.item-menu [data-entry="editPicture"]');
    };

    afterEach(() => TestBed.resetTestingModule());

    it('offers to edit pictures to those with the right, also with E', async () => {
        const { fixture, element, editorDialog } = await viewer(ALL_RIGHTS);
        fixture.componentInstance.open(item('Media/photo.jpg', { kind: 'image' }));
        await settle();

        expect(await editButton(element)).not.toBeNull();
        element.querySelector('dialog')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true }));
        expect(editorDialog.open).toHaveBeenCalledWith(expect.objectContaining({ path: 'Media/photo.jpg' }));

        fixture.componentInstance.open(item('Media/clip.mp4', { kind: 'video' }));
        await settle();
        expect(await editButton(element)).toBeNull();
    });

    it('greys it out without the right, as the listing does; hides it from a server without editor', async () => {
        const without = await viewer(ALL_RIGHTS.filter((r) => r !== 'files.edit'));
        without.fixture.componentInstance.open(item('Media/photo.jpg', { kind: 'image' }));
        await settle();
        expect((await editButton(without.element))!.getAttribute('aria-disabled')).toBe('true');

        TestBed.resetTestingModule();
        const older = await viewer(ALL_RIGHTS, false);
        older.fixture.componentInstance.open(item('Media/photo.jpg', { kind: 'image' }));
        await settle();
        expect(await editButton(older.element)).toBeNull();
    });
});
