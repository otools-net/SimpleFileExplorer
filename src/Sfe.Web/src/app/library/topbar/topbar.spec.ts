import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ConfigService } from '../../core/config.service';
import { SessionInfo } from '../../core/models/access.models';
import { ClientConfig } from '../../core/models/config.models';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { ApiMock, fakeConfig, item, LIBRARY, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { Shortcuts } from '../../keys/shortcuts.service';
import { ContextMenu } from '../../menus/context-menu';
import { ChangeFeed } from '../change-feed.service';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { LocationComponent } from '../location/location.component';
import { RemoveFromIndexDialog } from '../scan/remove-from-index.dialog';
import type { PhoneLinkDialog } from '../phone-link/phone-link.dialog';
import type { ScopeTagsDialog } from '../../tags/scope-tags.dialog';
import { ScanService } from '../scan/scan.service';
import { SidebarService } from '../sidebar/sidebar.service';
import { MainMenuComponent } from './main-menu.component';
import { SortMenu } from '../location/sort-menu';
import { Popovers } from './popovers.service';

let api: ApiMock;
let store: ListingStore;
let navigate: ReturnType<typeof vi.spyOn>;

async function setUp(config: Partial<ClientConfig> = {}): Promise<void> {
    localStorage.clear();
    api = mockApi();
    TestBed.configureTestingModule({ providers: testProviders(api) });
    await loadConfig(api, fakeConfig(config));
    store = TestBed.inject(ListingStore);
    navigate = vi.spyOn(store, 'navigate').mockImplementation(() => {});
    vi.spyOn(TestBed.inject(SidebarService), 'refresh').mockImplementation(() => {});
}

afterEach(() => vi.restoreAllMocks());

describe('LocationComponent', () => {
    let fixture: ComponentFixture<LocationComponent>;
    let element: HTMLElement;

    const crumbs = () => [...element.querySelectorAll('.crumbs > a, .crumbs > span')].map((c) => c.textContent!.trim());
    const nav = () => [...element.querySelectorAll<HTMLAnchorElement>('.folder-nav a')];
    const summary = () => element.querySelector('.summary')!.textContent!;
    const sortOptions = () =>
        TestBed.inject(SortMenu)
            .entries()
            .filter((e) => e.group === 'field')
            .map((e) => e.id.replace('sort-', ''));
    /** The entries of the menu that `selector` opens. */
    function menuOf(selector: string): string[] {
        element.querySelector<HTMLButtonElement>(selector)!.click();
        const menu = TestBed.inject(ContextMenu);
        const ids = menu
            .open()!
            .target.entries()
            .map((e) => e.id);
        menu.close();
        return ids;
    }

    async function show(
        path: string,
        q = '',
        items: LibraryItem[] = [],
        page: Partial<DirectoryListing> = {},
    ): Promise<void> {
        store.route.set({ path, q, sort: '', desc: false });
        if (q) api.search.mockResolvedValue({ query: q, path, items, limit: 50, hasMore: false, next: null });
        else
            api.browse.mockResolvedValue({
                path,
                name: '',
                parentPath: null,
                items,
                offset: 0,
                limit: 100,
                total: items.length,
                directoryCount: 0,
                fileCount: 0,
                ...page,
            });
        await store.load();
        fixture ??= TestBed.createComponent(LocationComponent);
        element = fixture.nativeElement;
        await settle();
    }

    beforeEach(async () => {
        await setUp({ rootName: 'Library' });
        api.siblings.mockResolvedValue({ path: '', previous: null, next: null, position: 0, count: 0 });
        fixture = undefined!;
    });

    it('shows the root and every folder down to the current one', async () => {
        await show('Media/2020/Summer');

        expect(crumbs()).toEqual(['Library', 'Media', '2020', 'Summer']);
        expect(element.querySelector('.crumbs [aria-current=page]')!.textContent).toBe('Summer');
    });

    it('adds the search after the folder searched in, which stays a link', async () => {
        await show('Media', 'beach');

        expect(crumbs()).toEqual(['Library', 'Media', 'Search “beach”']);
        expect(element.querySelector('.crumbs a:last-of-type')!.textContent).toBe('Media');
    });

    it('opens the tags of the folder browsed, or of the results of the search', async () => {
        const open = vi.fn();
        TestBed.inject(Dialogs).scopeTags.set({ open } as unknown as ScopeTagsDialog);
        const tags = () => {
            element.querySelector<HTMLButtonElement>('.location-more')!.click();
            const menu = TestBed.inject(ContextMenu);
            const entry = menu
                .open()!
                .target.entries()
                .find((e) => e.id === 'tags')!;
            menu.close();
            return entry;
        };

        await show('Media');
        tags().run!();
        expect(open).toHaveBeenLastCalledWith({ path: 'Media', recursive: false, query: null });

        await show('Media', 'beach');
        tags().run!();
        expect(open).toHaveBeenLastCalledWith({ path: 'Media', recursive: false, query: 'beach' });
    });

    it('sums up a folder and a search', async () => {
        await show('Media', '', [], { directoryCount: 2, fileCount: 1 });
        expect(summary()).toBe('2 folders · 1 file');

        await show('Media', 'x', [item('a.jpg'), item('b.jpg')]);
        expect(summary()).toBe('2 results in Media');
    });

    it('offers the parent, previous and next folders, disabled at the ends', async () => {
        api.siblings.mockResolvedValue({
            path: 'Media/B',
            previous: item('Media/A', { kind: 'directory' }),
            next: null,
            position: 2,
            count: 2,
        });
        await show('Media/B');

        expect(nav().map((a) => a.title)).toEqual([
            'Go up to “Media” (Backspace).',
            'Previous folder: “A”. This is folder 2 of 2.',
            'This is the last folder.',
        ]);
        expect(nav().map((a) => a.getAttribute('aria-disabled'))).toEqual(['false', 'false', 'true']);
    });

    it('names the root as the parent of a top folder, and has no folder links at the root or in a search', async () => {
        await show('Media');
        expect(nav()[0].title).toBe('Go up to “Library” (Backspace).');

        await show('');
        expect(nav()).toEqual([]);
        await show('Media', 'x');
        expect(nav()).toEqual([]);
    });

    it('offers the path, duration, resolution, rating, date taken and artist orders in searches only', async () => {
        await show('Media');
        expect(sortOptions()).toEqual(['name', 'modified', 'size', 'type']);

        await show('Media', 'x');
        expect(sortOptions()).toEqual([
            'name',
            'modified',
            'size',
            'type',
            'duration',
            'resolution',
            'rating',
            'taken',
            'artist',
            'path',
        ]);
    });

    it("leaves the default sort out of the URL, and flips the direction, from the sort button's menu", async () => {
        await show('Media');
        const sorts = TestBed.inject(SortMenu);
        const run = (id: string) => sorts.entries().find((e) => e.id === id)!.run!();
        expect(element.querySelector('.sort-button')!.textContent).toContain('Name');
        expect(menuOf('.sort-button')).toEqual(expect.arrayContaining(['sort-size', 'ascending', 'descending']));

        run('sort-size');
        expect(navigate).toHaveBeenLastCalledWith({ sort: 'size', desc: false }, { replace: true });
        run('sort-name');
        expect(navigate).toHaveBeenLastCalledWith({ sort: '', desc: false }, { replace: true });
        run('descending');
        expect(navigate).toHaveBeenLastCalledWith({ sort: '', desc: true }, { replace: true });
    });

    it('offers "+ New" with what the folder takes, and not in a search', async () => {
        await show('Media');
        expect(menuOf('.location-new')).toEqual(['newFolder', 'newFile', 'upload', 'uploadFolder']);

        await show('Media', 'beach');
        expect(element.querySelector('.location-new')).toBeNull();
    });

    it("copies the folder's full path from its menu only when the server allows it", async () => {
        await show('Media');
        expect(menuOf('.location-more')).not.toContain('copyPath');

        await loadConfig(api, fakeConfig({ rootPath: '/srv/' }));
        await settle();
        expect(menuOf('.location-more')).toContain('copyPath');
    });

    it('opens the folder\'s menu from its "⋯" (all its actions), or the search\'s', async () => {
        await show('Media');
        const more = element.querySelector<HTMLButtonElement>('.location-more')!;
        expect(more.title).toContain('Actions on this folder');
        more.click();
        const menu = TestBed.inject(ContextMenu);
        expect(menu.open()?.target.kind).toBe('background');
        expect(menu.open()?.trigger).toBe(more);
        expect(
            menu
                .open()!
                .target.entries()
                .map((entry) => entry.id),
        ).toEqual(expect.arrayContaining(['refresh']));
        more.click();
        expect(menu.open()).toBeNull();

        await show('Media', 'beach');
        expect(element.querySelector<HTMLButtonElement>('.location-more')!.title).toBe('Actions on this search.');
    });
});

describe('MainMenuComponent', () => {
    let fixture: ComponentFixture<MainMenuComponent>;
    let element: HTMLElement;

    const entry = (text: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('[role=menuitem]')].find((e) =>
            e.textContent!.trim().startsWith(text),
        );

    async function create(config: Partial<ClientConfig> = {}): Promise<void> {
        await setUp(config);
        fixture = TestBed.createComponent(MainMenuComponent);
        element = fixture.nativeElement;
        await settle();
    }

    it('opens and closes from its button', async () => {
        await create();
        const toggle = element.querySelector<HTMLButtonElement>('[aria-label=More]')!;

        toggle.click();
        await settle();
        expect(element.querySelector<HTMLElement>('#menu')!.hidden).toBe(false);
        expect(toggle.getAttribute('aria-expanded')).toBe('true');

        toggle.click();
        await settle();
        expect(element.querySelector<HTMLElement>('#menu')!.hidden).toBe(true);
    });

    it('offers the scans, the pages, the help, the keys, full screen and signing out', async () => {
        await create();

        expect(
            [...element.querySelectorAll('[role=menuitem]')].map((e) => e.textContent!.trim().split(/\s+/)[0]),
        ).toEqual([
            'admin',
            'Scan',
            'Remove',
            'Dashboard',
            'Library',
            'Activity',
            'Administration',
            'Help',
            'Command',
            'Keyboard',
            'Full',
            'Sign',
        ]);
        expect(element.querySelector('.menu-account')!.textContent).toContain('admin');
        expect(element.querySelector('.menu-account small')!.textContent).toBe('Library');
    });

    it('offers a visitor without an account the pages, the help, the keys, full screen and signing in', async () => {
        await create({ rights: [Rights.browse, Rights.viewFiles, Rights.viewTags], user: null, tenants: [] });

        expect([...element.querySelectorAll('[role=menuitem]')].map((e) => e.textContent!.trim())).toEqual([
            'Dashboard',
            'Library health',
            'Help',
            'Command palette…',
            'Keyboard shortcuts',
            'Full screen',
            'Sign in',
        ]);
        expect(element.querySelector('.menu-account')!.textContent).toContain('Visitor');
    });

    it('opens the help in a new tab', async () => {
        await create();

        const help = entry('Help') as unknown as HTMLAnchorElement;

        expect(help.getAttribute('href')).toBe('help');
        expect(help.target).toBe('_blank');
    });

    it('shows the administration page to an account with one of its rights only', async () => {
        await create({ rights: [Rights.browse, Rights.ownPassword] });

        expect(entry('Administration')).toBeDefined();
        expect(entry('Scan this folder')).toBeUndefined();
    });

    it("switches to the account's other libraries, starting the page again there", async () => {
        await create({ tenants: [LIBRARY, { id: 2, slug: 'films', name: 'Films' }] });
        api.switchTenant.mockResolvedValue({} as SessionInfo);
        const assign = vi.fn();
        vi.spyOn(window, 'location', 'get').mockReturnValue({ ...window.location, assign } as Location);

        entry('Films')!.click();
        await settle();

        expect(api.switchTenant).toHaveBeenCalledWith('films');
        expect(assign).toHaveBeenCalledWith(document.baseURI);
        expect(entry('Library')?.textContent?.trim()).toBe('Library health');
        vi.restoreAllMocks();
    });

    it('signs out, then shows the sign-in page', async () => {
        await create();
        api.signOut.mockResolvedValue({} as SessionInfo);
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

        entry('Sign out')!.click();
        await settle();

        expect(api.signOut).toHaveBeenCalled();
        expect(navigate).toHaveBeenCalledWith(['/login']);
        expect(TestBed.inject(ConfigService).config()).toBeNull();
    });

    it('toggles full screen, closing first', async () => {
        await create();
        const request = vi.fn(async () => {});
        document.documentElement.requestFullscreen = request;
        TestBed.inject(Popovers).toggle('menu');

        entry('Full screen')!.click();

        expect(request).toHaveBeenCalled();
        expect(TestBed.inject(Popovers).open()).toBeNull();
        delete (document.documentElement as Partial<HTMLElement>).requestFullscreen;
    });

    it('links to the administration page, closing first, so that "back" returns here', async () => {
        await create();
        TestBed.inject(Popovers).toggle('menu');
        await settle();
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
        const link = entry('Administration') as unknown as HTMLAnchorElement;

        expect(link.getAttribute('href')).toBe('/admin');
        link.click();
        await settle();

        expect(TestBed.inject(Popovers).open()).toBeNull();
        expect(String(navigate.mock.lastCall![0])).toBe('/admin');
        expect(navigate.mock.lastCall![1]).toEqual(expect.objectContaining({ state: { sfeFromLibrary: true } }));
    });

    it('links the account line to Administration › My account, closing first', async () => {
        await create();
        TestBed.inject(Popovers).toggle('menu');
        await settle();
        const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
        const link = element.querySelector<HTMLAnchorElement>('a.menu-account')!;

        expect(link.getAttribute('href')).toBe('/admin?section=account');
        link.click();
        await settle();

        expect(TestBed.inject(Popovers).open()).toBeNull();
        expect(String(navigate.mock.lastCall![0])).toBe('/admin?section=account');
        expect(navigate.mock.lastCall![1]).toEqual(expect.objectContaining({ state: { sfeFromLibrary: true } }));
    });

    it('keeps the account line plain without the rights of My account', async () => {
        await create({ rights: [Rights.browse, Rights.scan] });

        expect(element.querySelector('a.menu-account')).toBeNull();
        expect(element.querySelector('p.menu-account')!.textContent).toContain('admin');
    });

    it('closes before opening the removal from the index', async () => {
        await create();
        const removal = { open: vi.fn() };
        TestBed.inject(Dialogs).removeFromIndex.set(removal as unknown as RemoveFromIndexDialog);
        TestBed.inject(Popovers).toggle('menu');

        entry('Remove from index')!.click();

        expect(removal.open).toHaveBeenCalled();
        expect(TestBed.inject(Popovers).open()).toBeNull();
    });

    it('offers "Open on your phone" once its dialog is there, closing first', async () => {
        await create();
        expect(entry('Open on your phone')).toBeUndefined();

        const phoneLink = { open: vi.fn() };
        TestBed.inject(Dialogs).phoneLink.set(phoneLink as unknown as PhoneLinkDialog);
        TestBed.inject(Popovers).toggle('menu');
        await settle();
        entry('Open on your phone')!.click();

        expect(phoneLink.open).toHaveBeenCalled();
        expect(TestBed.inject(Popovers).open()).toBeNull();
    });

    it('opens the command palette and the list of keys, closing first', async () => {
        await create();
        const shortcuts = TestBed.inject(Shortcuts);
        TestBed.inject(Popovers).toggle('menu');

        entry('Command palette')!.click();
        const palette = shortcuts.palette();
        TestBed.inject(Popovers).toggle('menu');
        entry('Keyboard shortcuts')!.click();

        expect(palette).toBe(true);
        expect(shortcuts.sheet()).toBe(true);
        expect(shortcuts.palette()).toBe(false);
        expect(TestBed.inject(Popovers).open()).toBeNull();
        expect(entry('Command palette')!.title).toContain('Ctrl+K');
    });

    it('shows the version, with the commit when known', async () => {
        await create({ version: '1.2.3', commit: 'abc1234' });

        const version = element.querySelector<HTMLElement>('.menu-version > span')!;
        expect(version.textContent).toBe('SFE 1.2.3');
        expect(version.title).toBe('Version 1.2.3, commit abc1234');
        expect(element.querySelector('.mode-badge')).toBeNull();
    });

    it("shows the server's mode after the version, what it means in its hint", async () => {
        await create({ version: '1.2.3', mode: 'local' });

        const badge = element.querySelector<HTMLElement>('.menu-version .mode-badge')!;
        expect(badge.textContent).toBe('Local');
        expect(badge.dataset['mode']).toBe('local');
        expect(badge.title).toContain('only administrators sign in');

        TestBed.resetTestingModule();
        await create({ mode: 'external' });
        expect(element.querySelector('.mode-badge')!.textContent).toBe('External');
    });

    it('disables the scan while one runs', async () => {
        await create();
        api.scanStatus.mockResolvedValue({
            state: 'running',
            path: '',
            startedAt: 'x',
            finishedAt: null,
            directoriesScanned: 0,
            directoriesQueued: 0,
            filesIndexed: 0,
            removed: 0,
            errors: 0,
            currentDirectory: null,
            message: null,
            relinked: 0,
            missing: null,
        });
        TestBed.inject(ScanService).watch();
        await settle();

        expect(entry('Scan this folder')!.disabled).toBe(true);
        expect(entry('Scan this folder')!.title).toBe('A scan is in progress.');
    });
});

describe('MainMenuComponent keep alive', () => {
    let fixture: ComponentFixture<MainMenuComponent>;
    let element: HTMLElement;

    async function create(state: 'none' | 'ok' | 'failing', config: Partial<ClientConfig> = {}): Promise<void> {
        await setUp(config);
        TestBed.inject(ChangeFeed).keepAlive.set(state);
        fixture = TestBed.createComponent(MainMenuComponent);
        element = fixture.nativeElement;
        await settle();
    }

    const button = () => element.querySelector<HTMLButtonElement>('button[aria-haspopup=menu]')!;
    const badge = () => button().querySelector('.menu-keep-alive');
    const line = () => element.querySelector('.menu-keep-alive-line');

    it('shows nothing while keep alive is off', async () => {
        await create('none');

        expect(badge()).toBeNull();
        expect(line()).toBeNull();
        expect(button().title).toBe('Scanning, administration, your account and more.');
    });

    it('shows a green dot while the library folder answers', async () => {
        await create('ok');

        expect(badge()!.classList).not.toContain('failing');
        expect(badge()!.textContent).toBe('');
        expect(button().title).toContain('The network folder is answering.');
        expect(button().getAttribute('aria-label')).toBe('More');
        expect(line()!.textContent).toContain('Network folder answering');
    });

    it('shows a yellow ! when it does not, linking to its status for those with the right', async () => {
        await create('failing');

        expect(badge()!.classList).toContain('failing');
        expect(badge()!.textContent).toBe('!');
        expect(button().getAttribute('aria-label')).toBe('More (network folder not answering)');
        expect(line()!.tagName).toBe('A');
        expect(line()!.getAttribute('href')).toBe('/admin?section=keepAlive');
        expect(line()!.textContent).toContain('Network folder not answering');
    });

    it('follows the feed, and is a plain line without the right', async () => {
        await create('ok', { rights: [Rights.browse] });
        expect(line()!.tagName).toBe('P');

        TestBed.inject(ChangeFeed).keepAlive.set('failing');
        await settle();
        expect(badge()!.textContent).toBe('!');
    });

    it(
        'shows a yellow ! and a line of its own while the server does not answer, ' + 'even with keep alive off',
        async () => {
            await create('none');
            const feed = TestBed.inject(ChangeFeed);
            feed.serverLost.set(true);
            await settle();

            expect(badge()!.classList).toContain('failing');
            expect(badge()!.textContent).toBe('!');
            expect(button().getAttribute('aria-label')).toBe('More (server not answering)');
            expect(button().title).toContain("The server isn't answering.");
            expect(line()!.textContent).toContain('Server not answering');
            expect(element.querySelectorAll('.menu-keep-alive-line')).toHaveLength(1);

            // Back: as before (nothing, keep alive being off).
            feed.serverLost.set(false);
            await settle();
            expect(badge()).toBeNull();
            expect(line()).toBeNull();
        },
    );
});
