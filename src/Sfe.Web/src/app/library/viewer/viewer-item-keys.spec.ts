import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Rights } from '../../core/rights';
import { fakeConfig, item, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { FileTransfers } from '../../files/transfers/file-transfers';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { ViewerComponent } from './viewer.component';

describe('ViewerComponent › The listing keys on the file shown', () => {
    let fixture: ComponentFixture<ViewerComponent>;
    let element: HTMLElement;
    let dialogs: {
        delete: { open: ReturnType<typeof vi.fn> };
        name: { rename: ReturnType<typeof vi.fn> };
        properties: { open: ReturnType<typeof vi.fn> };
    };

    const photo = item('Media/photo.jpg', { kind: 'image' });
    const other = item('Media/other.jpg', { kind: 'image' });

    async function setUp(config = fakeConfig()): Promise<void> {
        const api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, config);
        const store = TestBed.inject(ListingStore);
        store.items.set([photo, other]);
        // The listing's selection is not what the keys act on in the viewer.
        store.select(other, true);
        dialogs = { delete: { open: vi.fn() }, name: { rename: vi.fn() }, properties: { open: vi.fn() } };
        const registry = TestBed.inject(Dialogs);
        registry.delete.set(dialogs.delete as never);
        registry.name.set(dialogs.name as never);
        registry.properties.set(dialogs.properties as never);
        fixture = TestBed.createComponent(ViewerComponent);
        element = fixture.nativeElement;
        await fixture.whenStable();
        fixture.componentInstance.open(photo);
        await settle();
    }

    function press(key: string, modifiers: KeyboardEventInit = {}): KeyboardEvent {
        const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
        element.querySelector('dialog')!.dispatchEvent(event);
        return event;
    }

    afterEach(() => {
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
    });

    it('deletes, renames and shows the properties of the file shown, not of the selection', async () => {
        await setUp();

        expect(press('Delete').defaultPrevented).toBe(true);
        expect(dialogs.delete.open).toHaveBeenCalledWith([photo], false);
        press('Delete', { shiftKey: true });
        expect(dialogs.delete.open).toHaveBeenLastCalledWith([photo], true);
        press('F2');
        expect(dialogs.name.rename).toHaveBeenCalledWith(photo);
        press('Enter', { altKey: true });
        expect(dialogs.properties.open).toHaveBeenCalledWith(photo);
    });

    it('keeps the file shown for a paste with Ctrl+C and Ctrl+X', async () => {
        await setUp();
        const transfers = TestBed.inject(FileTransfers);

        expect(press('c', { ctrlKey: true }).defaultPrevented).toBe(true);
        expect(transfers.clipboard()).toMatchObject({ kind: 'copy', items: [photo] });
        press('x', { ctrlKey: true });
        expect(transfers.clipboard()).toMatchObject({ kind: 'move', items: [photo] });
    });

    it('leaves the keys alone where the rights refuse', async () => {
        await setUp(limitedConfig([Rights.viewFiles]));

        expect(press('Delete').defaultPrevented).toBe(false);
        expect(press('F2').defaultPrevented).toBe(false);
        expect(press('Enter', { altKey: true }).defaultPrevented).toBe(false);
        expect(dialogs.delete.open).not.toHaveBeenCalled();
        expect(dialogs.name.rename).not.toHaveBeenCalled();
        expect(dialogs.properties.open).not.toHaveBeenCalled();
    });
});
