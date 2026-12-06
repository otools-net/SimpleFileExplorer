import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ApiMock, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ChangeFeed } from '../change-feed.service';
import { SubFolder, SubFolderPage } from '../library.models';
import { ListingStore } from '../listing.store';
import { FolderTreeComponent } from './folder-tree.component';

const folder = (path: string, hasChildren: boolean | null = true): SubFolder => ({
    name: path.split('/').at(-1) ?? '',
    path,
    hasChildren,
});

describe('FolderTreeComponent', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<FolderTreeComponent>;
    let element: HTMLElement;
    let pages: Record<string, SubFolderPage>;

    const links = () => [...element.querySelectorAll<HTMLAnchorElement>('.tree-link')];
    const names = () => links().map((link) => link.textContent!.trim());
    const link = (name: string) => links().find((l) => l.textContent!.trim() === name)!;
    const row = (name: string) => link(name).closest<HTMLElement>('.tree-row')!;

    async function create(): Promise<void> {
        fixture = TestBed.createComponent(FolderTreeComponent);
        element = fixture.nativeElement;
        await settle();
        await settle();
    }

    beforeEach(async () => {
        localStorage.clear();
        api = mockApi();
        pages = {
            '': { path: '', items: [folder('Photos'), folder('Music', false)], total: 2, next: null },
            Photos: { path: 'Photos', items: [folder('Photos/2024', false)], total: 1, next: null },
        };
        api.subFolders.mockImplementation((query: { path: string }) =>
            pages[query.path] ? Promise.resolve(pages[query.path]) : Promise.reject(new Error('no')),
        );
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
    });

    afterEach(() => vi.restoreAllMocks());

    it('shows the library and its folders, and opens one with its arrow', async () => {
        await create();
        expect(names()).toEqual(['Root', 'Photos', 'Music']);
        expect(row('Music').querySelector('.tree-toggle')).toBeNull();

        row('Photos').querySelector<HTMLButtonElement>('.tree-toggle')!.click();
        await settle();

        expect(names()).toEqual(['Root', 'Photos', '2024', 'Music']);
        expect(link('Photos').getAttribute('aria-expanded')).toBe('true');
        expect(JSON.parse(localStorage.getItem('sfe.folderTree.open.1')!)).toEqual(['Photos']);
    });

    it('reveals and marks the folder listed', async () => {
        TestBed.inject(ListingStore).route.set({ path: 'Photos/2024', q: '', sort: '', desc: false });
        await create();

        expect(names()).toEqual(['Root', 'Photos', '2024', 'Music']);
        expect(row('2024').classList).toContain('current');
        expect(link('2024').getAttribute('aria-current')).toBe('page');
        expect(link('2024').tabIndex).toBe(0);
    });

    it('lists a folder on a click, and its folders take dropped items into the library', async () => {
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
        await create();

        link('Music').click();

        expect(navigate).toHaveBeenCalledWith(['/'], { queryParams: expect.objectContaining({ path: 'Music' }) });
        expect(row('Music').getAttribute('data-drop')).toBe('Music');
        expect(row('Music').hasAttribute('data-drop-library')).toBe(true);
    });

    it('moves with the arrows and opens with the right arrow', async () => {
        await create();
        link('Root').focus();

        link('Root').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
        await settle();
        expect(document.activeElement).toBe(link('Photos'));

        link('Photos').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
        await settle();
        expect(names()).toContain('2024');
    });

    it('reads a folder again when the change feed tells it changed', async () => {
        await create();
        pages[''] = { ...pages[''], items: [...pages[''].items, folder('Videos', false)], total: 3 };

        TestBed.inject(ChangeFeed).changed({ path: '', origin: null });
        await settle(450);

        expect(names()).toEqual(['Root', 'Photos', 'Music', 'Videos']);
    });
});
