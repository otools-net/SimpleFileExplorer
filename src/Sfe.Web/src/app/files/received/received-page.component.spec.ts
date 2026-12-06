import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Router } from '@angular/router';
import { forgetReceived, readReceived, RECEIVED_CACHE } from '../../core/browser/received-inbox';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { HomeFolder } from '../../library/library.models';
import { FakeCaches } from '../../../testing/fake-caches';
import { ApiMock, fakeConfig, item, limitedConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ClientConfig } from '../../core/models/config.models';
import { UploadQueue } from '../uploads/uploads';
import { ReceivedPageComponent } from './received-page.component';

const HOME: HomeFolder = { path: 'Homes/tom', name: 'tom', exists: true, chosen: true, group: null, groupPath: null };

function listing(path: string, items: LibraryItem[], overrides: Partial<DirectoryListing> = {}): DirectoryListing {
    return {
        path,
        name: path.split('/').pop() ?? '',
        parentPath: null,
        items,
        offset: 0,
        limit: 200,
        total: items.length,
        directoryCount: items.length,
        fileCount: 0,
        ...overrides,
    };
}

/** A file shared to SFE, as the worker keeps it. */
function shared(name: string, body: string): Response {
    return new Response(body, {
        headers: { 'Content-Type': 'image/jpeg', 'X-Sfe-Name': encodeURIComponent(name), 'X-Sfe-Modified': '1000' },
    });
}

describe('upload shared files page', () => {
    let api: ApiMock;
    let storage: FakeCaches;
    let add: ReturnType<typeof vi.fn>;

    async function render(config: ClientConfig, query: Record<string, string> = {}): Promise<HTMLElement> {
        api.config.mockResolvedValue(config);
        const route = { snapshot: { queryParamMap: convertToParamMap(query) } };
        TestBed.configureTestingModule({
            providers: [
                ...testProviders(api),
                { provide: UploadQueue, useValue: { add } },
                { provide: ActivatedRoute, useValue: route },
            ],
        });
        const fixture = TestBed.createComponent(ReceivedPageComponent);
        fixture.detectChanges();
        await settle();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    const state = (element: HTMLElement) => element.querySelector('main')?.getAttribute('data-state');
    const uploadButton = (element: HTMLElement) => element.querySelector<HTMLButtonElement>('[data-upload]');

    beforeEach(async () => {
        api = mockApi();
        api.homeFolder.mockResolvedValue(HOME);
        api.browse.mockResolvedValue(listing('Homes/tom', [item('Homes/tom/Camera', { kind: 'directory' })]));
        add = vi.fn(() => Promise.resolve());
        storage = new FakeCaches();
        vi.stubGlobal('caches', storage);
        const inbox = await storage.open(RECEIVED_CACHE);
        await inbox.put('http://localhost/share-inbox/1', shared('second.jpg', 'bb'));
        await inbox.put('http://localhost/share-inbox/0', shared('first photo.jpg', 'aaa'));
    });

    afterEach(() => {
        vi.unstubAllGlobals();
        vi.restoreAllMocks();
        TestBed.resetTestingModule();
    });

    it('reads the files shared, in their order, with their names and dates', async () => {
        const files = await readReceived();

        expect(files.map((picked) => [picked.name, picked.file.lastModified])).toEqual([
            ['first photo.jpg', 1000],
            ['second.jpg', 1000],
        ]);
        await forgetReceived();
        expect(await readReceived()).toEqual([]);
    });

    it('proposes the home folder, then uploads the files into the folder open and opens it', async () => {
        const element = await render(fakeConfig());

        expect(state(element)).toBe('ready');
        expect(element.textContent).toContain('You shared 2 files with SFE');
        expect(api.browse).toHaveBeenCalledWith(expect.objectContaining({ path: 'Homes/tom' }));
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

        uploadButton(element)!.click();
        await settle();

        expect(navigate).toHaveBeenCalledWith(['/'], { queryParams: { path: 'Homes/tom' } });
        const [files, target, connection] = add.mock.calls[0] as [{ name: string }[], string, null];
        expect([files.map((picked) => picked.name), target, connection]).toEqual([
            ['first photo.jpg', 'second.jpg'],
            'Homes/tom',
            null,
        ]);
        expect(await storage.has(RECEIVED_CACHE)).toBe(false);
    });

    it('refuses a folder where the account may not upload', async () => {
        api.browse.mockResolvedValue(
            listing('Homes/tom', [], { access: { rights: [Rights.browse], pathOnly: false } }),
        );

        const element = await render(fakeConfig());

        expect(uploadButton(element)!.disabled).toBe(true);
        expect(element.textContent).toContain("You can't upload files into this folder.");
    });

    it('tells an account without the right to upload why, and lets it discard the files', async () => {
        const element = await render(limitedConfig([Rights.browse]));

        expect(state(element)).toBe('noRight');
        expect(uploadButton(element)).toBeNull();
        expect(element.textContent).toContain("Your account can't upload files in this space.");
        vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

        element.querySelector<HTMLButtonElement>('[data-discard]')!.click();
        await settle();

        expect(await storage.has(RECEIVED_CACHE)).toBe(false);
        expect(add).not.toHaveBeenCalled();
    });

    it('asks a visitor without an account to sign in, and keeps the files meanwhile', async () => {
        const element = await render(limitedConfig([Rights.browse], { user: null }));

        expect(state(element)).toBe('signIn');
        expect(element.querySelector('a[href*="login"]')?.getAttribute('href')).toContain('return=%2Freceived');
        expect(await storage.has(RECEIVED_CACHE)).toBe(true);
    });

    it('says when nothing waits, and when the files could not be kept', async () => {
        await forgetReceived();
        expect(state(await render(fakeConfig()))).toBe('empty');
        TestBed.resetTestingModule();

        const element = await render(fakeConfig(), { failed: '' });
        expect(state(element)).toBe('failed');
        expect(element.textContent).toContain('could not keep the shared files');
    });
});
