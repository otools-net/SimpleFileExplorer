import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, fakeCanvases, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { ContextMenu, ContextMenuComponent } from '../menus/context-menu';
import { copyChoices, quickCopyPlace, rememberCopyPlace } from './copy-places';
import { EditedCopyPlaces } from './editor.models';
import { PICTURE_LOADER } from './edits';
import { ImageEditorDialog } from './image-editor.dialog';

/** A decoded picture of the given size (jsdom decodes nothing). */
function picture(width: number, height: number): HTMLImageElement {
    const image = document.createElement('img');
    Object.defineProperty(image, 'naturalWidth', { value: width });
    Object.defineProperty(image, 'naturalHeight', { value: height });
    return image;
}

const both: EditedCopyPlaces = { outputFolder: 'Edited/Media', output: true, beside: true };

afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
});

describe('copy places', () => {
    it('asks nothing with one place, or with a server that does not say', () => {
        expect(copyChoices(undefined, vi.fn())).toBeNull();
        expect(copyChoices({ outputFolder: null, output: true, beside: true }, vi.fn())).toBeNull();
        expect(quickCopyPlace(undefined)).toBe('output');
        expect(quickCopyPlace({ outputFolder: null, output: true, beside: true })).toBe('output');
    });

    it('offers both places, the one chosen last first, greyed where this account may not write', () => {
        const save = vi.fn();
        expect(copyChoices(both, save)!.map((entry) => entry.id)).toEqual(['copy-output', 'copy-beside']);

        rememberCopyPlace('beside');
        const choices = copyChoices({ ...both, output: false }, save)!;
        expect(choices.map((entry) => [entry.id, Boolean(entry.disabled)])).toEqual([
            ['copy-beside', false],
            ['copy-output', true],
        ]);
        expect(choices[1].title).toBe('You may not add files to “Edited/Media”.');
        choices[0].run!();
        expect(save).toHaveBeenCalledWith('beside');
    });

    it('saves with Ctrl+S where the last copy went, else where this account may write', () => {
        rememberCopyPlace('beside');
        expect(quickCopyPlace(both)).toBe('beside');
        expect(quickCopyPlace({ ...both, beside: false })).toBe('output');
        expect(quickCopyPlace({ ...both, beside: false, output: false })).toBeNull();
    });
});

describe('ImageEditorDialog › Save a copy', () => {
    let fixture: ComponentFixture<ImageEditorDialog>;
    let element: HTMLElement;
    let api: ApiMock;

    const copyButton = () => element.querySelector<HTMLButtonElement>('[data-save="copy"]')!;

    async function openEdited(): Promise<void> {
        api = mockApi();
        api.editedImageAccess.mockResolvedValue({
            version: 'v1',
            overwrite: false,
            permanent: false,
            copyPlaces: both,
        });
        api.saveEditedImage.mockResolvedValue({ path: 'Media/photo (edited).jpg', width: 4000, height: 3000, size: 9 });
        TestBed.configureTestingModule({
            providers: testProviders(api, {
                provide: PICTURE_LOADER,
                useValue: () => Promise.resolve(picture(4000, 3000)),
            }),
        });
        await loadConfig(api);
        fakeCanvases();
        TestBed.createComponent(ContextMenuComponent);
        fixture = TestBed.createComponent(ImageEditorDialog);
        element = fixture.nativeElement;
        await fixture.whenStable();
        await fixture.componentInstance.open(item('Media/photo.jpg', { kind: 'image' }));
        await settle();
        element.querySelector<HTMLButtonElement>('[data-tool="rotate"]')!.click();
        await settle();
        element.querySelector<HTMLButtonElement>('[data-turn="rotate-right"]')!.click();
        await settle();
    }

    afterEach(() => TestBed.resetTestingModule());

    it('is the main button, and asks where with two places; the place picked is remembered', async () => {
        await openEdited();
        expect(copyButton().classList).toContain('primary');
        expect(element.querySelector('.editor-destination')!.textContent).toContain('asks where the new file goes');

        copyButton().click();
        await settle();
        const menu = TestBed.inject(ContextMenu);
        const entries = menu.open()!.target.entries();
        expect(entries.map((entry) => entry.label)).toEqual(['In “Edited/Media”', 'Next to the original']);
        entries[1].run!();
        await settle(10);

        expect(api.saveEditedImage).toHaveBeenCalledWith('Media/photo.jpg', expect.any(Blob), 'beside');
        expect(quickCopyPlace(both)).toBe('beside');
    });

    it('saves at once with Ctrl+S, where the last copy went', async () => {
        rememberCopyPlace('beside');
        await openEdited();

        element
            .querySelector('dialog')!
            .dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }));
        await settle(10);

        expect(api.saveEditedImage).toHaveBeenCalledWith('Media/photo.jpg', expect.any(Blob), 'beside');
        expect(TestBed.inject(ContextMenu).open()).toBeNull();
    });
});
