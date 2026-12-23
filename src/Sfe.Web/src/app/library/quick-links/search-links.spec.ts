import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ConfigService } from '../../core/config.service';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { ContextMenu, MenuEntry } from '../../menus/context-menu';
import { ALL_RIGHTS, ApiMock, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { Dialogs } from '../dialogs.service';
import { QuickLink } from '../library.models';
import { ListingStore } from '../listing.store';
import { searchName } from '../search-explain/search-explain';
import { SearchBoxComponent } from '../topbar/search-box.component';
import { QuickLinksComponent } from './quick-links.component';
import { QuickLinksService } from './quick-links.service';
import { saveSearchEntry } from './save-search';
import { SearchLinkDialog } from './search-link.dialog';

const FOLDER: QuickLink = { id: 1, path: 'Media', name: 'Media', kind: 'directory', extension: null, exists: true };
const HOLIDAYS: QuickLink = {
    id: 7,
    path: 'Media',
    name: 'Holidays',
    kind: 'directory',
    extension: null,
    exists: true,
    query: 'holiday e:jpg',
    order: { field: 'modified', descending: true },
};

/** The sidebar's quick links, the search box and the dialog naming a search, as the listing page has them. */
@Component({
    selector: 'sfe-saved-searches-host',
    imports: [QuickLinksComponent, SearchBoxComponent, SearchLinkDialog],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <form sfeSearchBox></form>
        <aside class="sidebar"><section sfeQuickLinks></section></aside>
        <sfe-search-link-dialog />
    `,
})
class HostComponent {}

describe('Saved searches', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<HostComponent>;
    let element: HTMLElement;
    let store: ListingStore;

    const rows = () => [...element.querySelectorAll<HTMLElement>('li.quick-link')];
    /** The search box's options menu holds "Save this search…" when the search can be saved. */
    async function saveEntry(): Promise<MenuEntry | undefined> {
        const menu = TestBed.inject(ContextMenu);
        menu.close();
        element.querySelector<HTMLButtonElement>('.search-options-button')!.click();
        await settle();
        const entry = menu
            .open()!
            .target.entries()
            .find((e) => e.id === 'saveSearch');
        menu.close();
        return entry;
    }
    const nameField = () => document.querySelector<HTMLInputElement>('sfe-search-link-dialog input[name=name]')!;

    async function create(links: QuickLink[], rights: string[] = ALL_RIGHTS): Promise<void> {
        api.quickLinks.mockResolvedValue(links);
        await loadConfig(api, limitedConfig(rights));
        fixture = TestBed.createComponent(HostComponent);
        element = fixture.nativeElement;
        await settle();
        fixture.detectChanges();
    }

    async function search(q: string, extra: { c?: number; all?: boolean } = {}): Promise<void> {
        store.route.set({ path: 'Media', q, sort: 'size', desc: true, ...extra });
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        store = TestBed.inject(ListingStore);
        vi.spyOn(store, 'navigate').mockImplementation(() => {});
        vi.spyOn(TestBed.inject(ToastService), 'show').mockImplementation(() => {});
        HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
            this.open = true;
        };
    });

    afterEach(() => vi.restoreAllMocks());

    it('shows a saved search with a search icon, opening its search in its folder and order', async () => {
        await create([FOLDER, HOLIDAYS]);

        const [folder, holidays] = rows();
        const target = holidays.querySelector<HTMLAnchorElement>('.quick-link-target')!;
        expect(holidays.dataset['kind']).toBe('search');
        expect(holidays.dataset['quickLink']).toBe('/7');
        expect(folder.dataset['quickLink']).toBe('Media');
        expect(target.querySelector('use')!.getAttribute('href')).toBe('#i-search');
        const href = decodeURIComponent(target.getAttribute('href')!).replace(/\+/g, ' ');
        expect(href).toContain('path=Media');
        expect(href).toContain('q=holiday e:jpg');
        expect(href).toContain('sort=modified');
        expect(href).toContain('desc=1');
        expect(target.title).toBe('Search for “holiday e:jpg” in /Media.');
    });

    it('marks the saved search shown as the current page', async () => {
        await create([FOLDER, HOLIDAYS]);
        await search('holiday e:jpg');
        expect(rows()[1].classList).toContain('current');
        expect(rows()[0].classList).not.toContain('current');
    });

    it('moves, removes and renames a saved search by its id, never by its folder', async () => {
        await create([FOLDER, HOLIDAYS]);
        const links = TestBed.inject(QuickLinksService);
        api.moveQuickLinks.mockResolvedValue([HOLIDAYS, FOLDER]);
        api.removeQuickLinkId.mockResolvedValue([FOLDER]);
        api.renameSearchLink.mockResolvedValue([FOLDER, { ...HOLIDAYS, name: 'Summer' }]);

        await links.move('/7', 0);
        await links.rename(HOLIDAYS, 'Summer');
        await links.remove('/7');

        expect(api.moveQuickLinks).toHaveBeenCalledWith([7], 0);
        expect(api.renameSearchLink).toHaveBeenCalledWith(7, 'Summer');
        expect(api.removeQuickLinkId).toHaveBeenCalledWith(7);
        expect(api.removeQuickLink).not.toHaveBeenCalled();
        expect(links.has('Media')).toBe(true);
    });

    it("has a menu: search, a new tab, rename, tag every match, then the link's place", async () => {
        await create([FOLDER, HOLIDAYS]);
        const dialogs = TestBed.inject(Dialogs);
        const scopeTags = { open: vi.fn() };
        dialogs.scopeTags.set(scopeTags as never);
        const menu = TestBed.inject(ContextMenu);
        rows()[1]
            .querySelector('.quick-link-name')!
            .dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true }));
        const entries = menu.open()!.target.entries();
        const entry = (id: string) => entries.find((e) => e.id === id)!;

        expect(entries.map((e) => e.id)).toEqual(['open', 'newTab', 'rename', 'tagMatches', 'moveUp', 'remove']);
        entry('open').run!();
        entry('tagMatches').run!();

        expect(store.navigate).toHaveBeenCalledWith({
            c: null,
            all: false,
            path: 'Media',
            q: 'holiday e:jpg',
            sort: 'modified',
            desc: true,
        });
        expect(scopeTags.open).toHaveBeenCalledWith({ path: 'Media', recursive: false, query: 'holiday e:jpg' });
        expect(entry('remove').title).toBe('Take the search “Holidays” out of the quick links.');
    });

    it('offers tagging the matches only with the right to tag', async () => {
        await create(
            [HOLIDAYS],
            ALL_RIGHTS.filter((right) => right !== Rights.assignTags),
        );
        TestBed.inject(Dialogs).scopeTags.set({ open: vi.fn() } as never);
        rows()[0]
            .querySelector('.quick-link-name')!
            .dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true }));
        const ids = TestBed.inject(ContextMenu)
            .open()!
            .target.entries()
            .map((e) => e.id);
        expect(ids).not.toContain('tagMatches');
    });

    it('saves the search shown under the name typed, its wording proposed', async () => {
        await create([FOLDER]);
        expect(await saveEntry()).toBeUndefined();
        api.addSearchLink.mockResolvedValue([FOLDER, HOLIDAYS]);

        await search('holiday e:jpg');
        const save = await saveEntry();
        expect(save).toBeDefined();
        save!.run!();
        // The search's wording, proposed as the name, is loaded when the button is clicked.
        await vi.waitFor(() => {
            fixture.detectChanges();
            expect(nameField().value).toBe(searchName('holiday e:jpg'));
        });
        nameField().value = ' Holidays ';
        nameField().dispatchEvent(new Event('input'));
        fixture.detectChanges();
        document.querySelector<HTMLFormElement>('#search-link-form')!.dispatchEvent(new Event('submit'));
        await settle();

        expect(api.addSearchLink).toHaveBeenCalledWith({
            name: 'Holidays',
            query: 'holiday e:jpg',
            path: 'Media',
            sort: 'size',
            descending: true,
        });
        expect(TestBed.inject(QuickLinksService).searches()).toEqual([HOLIDAYS]);
    });

    it("doesn't offer saving a search of a connection, of everywhere, or without the right", async () => {
        await create([]);
        const dialogs = TestBed.inject(Dialogs);
        await search('cats', { c: 3 });
        expect(await saveEntry()).toBeUndefined();
        await search('cats', { all: true });
        expect(await saveEntry()).toBeUndefined();
        await search('cats');
        expect(await saveEntry()).toBeDefined();
        expect(saveSearchEntry(store.route(), TestBed.inject(ConfigService), dialogs)).toHaveLength(1);
    });

    it('proposes the wording of the search as its name', () => {
        expect(searchName('cat -kitten')).toBe('Files with “cat” but without “kitten” in their name');
        expect(searchName('  ')).toBe('');
    });
});
