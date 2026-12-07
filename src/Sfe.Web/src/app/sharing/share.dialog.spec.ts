import { TestBed } from '@angular/core/testing';
import { ApiMock, fakeConfig, loadConfig, mockApi, settle, testProviders, type } from '../../testing/fakes';
import { share } from '../../testing/shares';
import { ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { Dialogs } from '../library/dialogs.service';
import { ShareDialog } from './share.dialog';
import { SharesConfig } from './share.models';
import { SharesApi } from './shares-api';

vi.mock('qrcode', () => ({ toDataURL: vi.fn(async (text: string) => `data:image/png;base64,${btoa(text)}`) }));

const ON: SharesConfig = { on: true, maxDays: 0, requirePassword: false, maxItems: 1000 };

let api: ApiMock;
let shares: { create: ReturnType<typeof vi.fn>; change: ReturnType<typeof vi.fn> };

async function setUp(rules: SharesConfig = ON) {
    api = mockApi();
    shares = { create: vi.fn(), change: vi.fn() };
    TestBed.configureTestingModule({ providers: testProviders(api, { provide: SharesApi, useValue: shares }) });
    await loadConfig(api, fakeConfig({ shares: rules }));
    const fixture = TestBed.createComponent(ShareDialog);
    fixture.detectChanges();
    await settle();
    return { fixture, dialog: fixture.componentInstance, element: fixture.nativeElement as HTMLElement };
}

async function render(fixture: { detectChanges(): void }): Promise<void> {
    await settle();
    fixture.detectChanges();
    await settle();
    fixture.detectChanges();
}

function field<T extends HTMLElement>(element: HTMLElement, name: string): T {
    return element.querySelector<T>(`[data-${name}]`)!;
}

afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
});

describe('ShareDialog', () => {
    it('registers itself, makes a link of a file with the options chosen, then shows it with its QR code', async () => {
        const { fixture, dialog, element } = await setUp();
        expect(TestBed.inject(Dialogs).share()).toBe(dialog);
        shares.create.mockResolvedValue(share({ kind: 'file', path: 'Media/beach.jpg', link: 'share#token' }));

        await dialog.open({ kind: 'path', path: 'Media/beach.jpg', name: 'beach.jpg', folder: false });
        await render(fixture);
        expect(element.querySelector('h2')!.textContent).toBe('Share “beach.jpg”');
        expect(field<HTMLSelectElement>(element, 'share-expiry').value).toBe('30');
        expect(field(element, 'share-subfolders')).toBeNull();
        type(field<HTMLInputElement>(element, 'share-label'), 'Beach');
        type(field<HTMLInputElement>(element, 'share-password'), 'blue-river-7');
        field<HTMLInputElement>(element, 'share-downloads').click();
        await render(fixture);
        field<HTMLButtonElement>(element, 'share-save').click();
        await render(fixture);

        expect(shares.create).toHaveBeenCalledWith(
            { path: 'Media/beach.jpg' },
            expect.objectContaining({ label: 'Beach', password: 'blue-river-7', allowDownload: false }),
        );
        expect(field<HTMLInputElement>(element, 'share-address').value).toBe(
            new URL('share#token', document.baseURI).href,
        );
        expect(field<HTMLImageElement>(element, 'share-qr').src).toContain('data:image/png');
        expect(element.querySelector('h2')!.textContent).toBe('Link ready');
    });

    it('offers only the ends that the space allows, and checks a date against them', async () => {
        const { fixture, dialog, element } = await setUp({ ...ON, maxDays: 14 });

        await dialog.open({ kind: 'path', path: 'Media', name: 'Media', folder: true });
        await render(fixture);
        const expiry = field<HTMLSelectElement>(element, 'share-expiry');
        expect([...expiry.options].map((option) => option.value)).toEqual(['1', '7', '14', 'date']);
        expect(expiry.value).toBe('14');
        expect(field(element, 'share-subfolders')).not.toBeNull();
    });

    it("says why a link can't be made: too many items, then public links turned off meanwhile", async () => {
        const { fixture, dialog, element } = await setUp({ ...ON, maxItems: 1 });
        const items = [
            { path: 'a.jpg', name: 'a.jpg', folder: false },
            { path: 'b.jpg', name: 'b.jpg', folder: false },
        ];

        await dialog.open({ kind: 'items', items });
        await render(fixture);
        expect(field(element, 'share-problem').textContent).toContain('at most 1 item');
        expect(field<HTMLButtonElement>(element, 'share-save').disabled).toBe(true);

        await dialog.open({ kind: 'items', items: items.slice(0, 1) });
        shares.create.mockRejectedValue(new ApiError(409, 'Off', null, 'shares-off'));
        await render(fixture);
        field<HTMLButtonElement>(element, 'share-save').click();
        await render(fixture);
        expect(field(element, 'share-problem').textContent).toContain('Public links are off in this space');
    });

    it('changes a link: only what changed, and closes with a toast', async () => {
        const { fixture, dialog, element } = await setUp();
        const editing = share({ hasPassword: true, label: 'Trip' });
        shares.change.mockResolvedValue({ ...editing, allowDownload: false });

        await dialog.edit(editing);
        await render(fixture);
        expect(element.querySelector('h2')!.textContent).toBe('Change the link “Trip”');
        expect(field<HTMLSelectElement>(element, 'share-expiry').value).toBe('keep');
        field<HTMLInputElement>(element, 'share-downloads').click();
        await render(fixture);
        field<HTMLButtonElement>(element, 'share-save').click();
        await render(fixture);

        const update = shares.change.mock.calls[0][1];
        expect(shares.change.mock.calls[0][0]).toBe(7);
        expect(update).toMatchObject({ label: 'Trip', allowDownload: false, newAddress: false });
        expect(update).not.toHaveProperty('password');
        expect(update).not.toHaveProperty('expires');
        expect(TestBed.inject(ToastService).toasts().at(-1)!.message).toBe('Link “Trip” changed.');
    });

    it('makes a link to a collection, which says that it follows the collection and has no folders', async () => {
        const { fixture, dialog, element } = await setUp();
        shares.create.mockResolvedValue(
            share({ kind: 'collection', path: null, collectionId: 4, collectionName: 'Holidays', link: 'share#t' }),
        );

        await dialog.open({ kind: 'collection', id: 4, name: 'Holidays' });
        await render(fixture);
        expect(element.querySelector('h2')!.textContent).toBe('Share “Holidays”');
        expect(field(element, 'share-collection').textContent).toContain('Files that you add later appear');
        expect(field(element, 'share-subfolders')).toBeNull();
        field<HTMLButtonElement>(element, 'share-save').click();
        await render(fixture);

        expect(shares.create).toHaveBeenCalledWith({ collection: 4 }, expect.anything());
        expect(element.querySelector('h2')!.textContent).toBe('Link ready');
    });
});
