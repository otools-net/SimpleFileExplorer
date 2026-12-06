import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ApiError } from '../core/api/api.service';
import { ClientConfig } from '../core/models/config.models';
import { TaskInfo } from '../core/models/task.models';
import { Rights } from '../core/rights';
import { ListingStore } from '../library/listing.store';
import { ContextMenu } from '../menus/context-menu';
import { showChip } from './admin-page.component';
import {
    ApiMock,
    adminPageProviders,
    fakeConfig,
    loadConfig,
    mockApi,
    setMediaQuery,
    settle,
    tag,
} from '../../testing/fakes';
import { ADMIN_GROUPS, ADMIN_SECTIONS, groupId } from './admin-sections';

let api: ApiMock;
let harness: RouterTestingHarness;
let element: HTMLElement;

async function setUp(config: Partial<ClientConfig> = {}): Promise<void> {
    localStorage.clear();
    setMediaQuery('(prefers-color-scheme: light)', false);
    setMediaQuery('(max-width: 760px)', false);
    api = mockApi();
    TestBed.configureTestingModule({ providers: adminPageProviders(api) });
    await loadConfig(api, fakeConfig(config));
    api.settings.mockResolvedValue({ values: {}, customized: false });
    harness = await RouterTestingHarness.create();
    element = harness.fixture.nativeElement;
}

async function open(url: string, state?: Record<string, unknown>): Promise<void> {
    await TestBed.inject(Router).navigateByUrl(url, { state });
    await settle();
}

const url = () => TestBed.inject(Router).url;
const heading = () => element.querySelector('.admin-head h2')!.textContent;
/** The breadcrumbs shown (CSS hides the group's on phones, jsdom doesn't). */
const crumbs = () => [...element.querySelectorAll('.admin-crumbs li')].map((li) => li.textContent!.trim());
/** The section in the breadcrumbs when the page shown is one of its sub-pages. */
const eyebrow = () => element.querySelector('.admin-crumbs li:nth-child(3) a')?.textContent ?? null;
/** The links of the sections in the sidebar. */
const navItem = (title: string) =>
    [...element.querySelectorAll<HTMLAnchorElement>('.admin-nav > ul > li > a')].find(
        (a) => a.querySelector('span')!.textContent === title,
    )!;
/** The sub-pages listed under the open section. */
const subItems = () => [...element.querySelectorAll<HTMLAnchorElement>('.admin-subnav a')];
const subItem = (title: string) => subItems().find((a) => a.querySelector('span')!.textContent === title)!;
const currentSubItem = () => element.querySelector<HTMLAnchorElement>('.admin-subnav a[aria-current=page]')!;
/** The sub-pages as chips (phones). */
const chips = () => [...element.querySelectorAll<HTMLButtonElement>('.admin-chips [role=tab]')];
const selectedChip = () => element.querySelector<HTMLButtonElement>('.admin-chips [role=tab][aria-selected=true]')!;

afterEach(() => vi.restoreAllMocks());

describe('AdminPageComponent', () => {
    beforeEach(() => setUp());

    it('lists its sections by group, and opens on their overview, as cards with their sub-pages', async () => {
        await open('/admin');

        expect([...element.querySelectorAll('.admin-nav h2')].map((h) => h.textContent)).toEqual(
            ADMIN_GROUPS.map((g) => g.title),
        );
        expect(
            [...element.querySelectorAll('.admin-nav > ul > li > a')].map((a) => a.querySelector('span')!.textContent),
        ).toEqual(ADMIN_SECTIONS.map((s) => s.title));
        expect(heading()).toBe('Administration');
        expect(element.querySelector('.admin-crumbs')).toBeNull();
        expect(element.querySelector('.admin-nav a.open, .admin-nav [aria-current]')).toBeNull();
        expect(subItems()).toHaveLength(0);
        expect(document.title).toBe('Administration – SFE');

        expect([...element.querySelectorAll('.admin-overview h3')].map((h) => h.id)).toEqual(
            ADMIN_GROUPS.map((g) => groupId(g.id)),
        );
        const cards = [...element.querySelectorAll('.admin-card')];
        expect(cards.map((c) => c.querySelector('.admin-card-title span')!.textContent)).toEqual(
            ADMIN_SECTIONS.map((s) => s.title),
        );
        const playback = cards.find((c) => c.querySelector('.admin-card-title span')!.textContent === 'Playback')!;
        expect(playback.querySelector('p')!.textContent).toBe(
            ADMIN_SECTIONS.find((s) => s.id === 'playback')!.description,
        );
        expect([...playback.querySelectorAll('.admin-card-pages a')].map((a) => a.textContent!.trim())).toEqual([
            'Player',
            'Streaming',
            'Video streams',
        ]);
        // A section with one page has no page links.
        expect(cards.find((c) => c.textContent!.includes('Thumbnails'))!.querySelector('.admin-card-pages')).toBeNull();

        [...playback.querySelectorAll<HTMLAnchorElement>('.admin-card-pages a')][1].click();
        await settle();
        expect(url()).toBe('/admin?section=playback&page=streaming');
        expect(heading()).toBe('Streaming');
    });

    it('has a menu of its own (back, reload, its address), and link menus on its links', async () => {
        await open('/admin');
        const menu = TestBed.inject(ContextMenu);

        expect(menu.page()).toMatchObject({ kind: 'page', name: 'Administration' });
        expect(
            menu
                .page()!
                .entries()
                .map((entry) => entry.id),
        ).toEqual(['back', 'reload', 'newTab', 'copyLink']);
        // A section's link: the link's menu (the page's menu takes the right clicks nothing else handles).
        const link = navItem(ADMIN_SECTIONS[0].title);
        const event = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
        Object.defineProperty(event, 'target', { value: link.querySelector('span') });
        menu.fromPage(event);
        expect(menu.open()?.target).toMatchObject({ kind: 'appLink', name: ADMIN_SECTIONS[0].title });
    });

    it('opens on the first sub-page of a section', async () => {
        await open('/admin?section=account');

        expect(ADMIN_SECTIONS[0].id).toBe('account');
        expect(eyebrow()).toBe('My account');
        expect(heading()).toBe('Settings');
        expect(navItem('My account').classList).toContain('open');
        // Only the open section lists its sub-pages, the current one marked.
        expect(subItems().map((a) => a.textContent!.trim())).toEqual(ADMIN_SECTIONS[0].subpages.map((p) => p.title));
        expect(currentSubItem().textContent!.trim()).toBe('Settings');
        expect(navItem('My account').getAttribute('aria-current')).toBeNull();
        expect(chips()).toHaveLength(0);
        expect(document.title).toBe('Settings – My account – Administration – SFE');
    });

    it('lists nothing under a section with a single page', async () => {
        await open('/admin?section=thumbnails');

        expect(heading()).toBe('Thumbnails');
        expect(eyebrow()).toBeNull();
        expect(crumbs()).toEqual(['Administration', 'Media', 'Thumbnails']);
        expect(subItems()).toHaveLength(0);
        expect(navItem('Thumbnails').getAttribute('aria-current')).toBe('page');
        expect(document.title).toBe('Thumbnails – Administration – SFE');
    });

    it('opens the section and sub-page of its address, the first sub-page when unknown', async () => {
        api.tags.mockResolvedValue({ matches: [tag('Cat')], descendants: [] });

        await open('/admin?section=tags&page=nope');

        expect(eyebrow()).toBe('Tags');
        expect(heading()).toBe('All tags');
        expect(subItems().map((a) => a.textContent!.trim())).toEqual(['All tags', 'Settings']);
        expect(currentSubItem().textContent!.trim()).toBe('All tags');
        expect(api.tags).toHaveBeenCalledWith({ q: '', limit: 1000 });
        expect(element.querySelector('.tag-row')!.textContent).toContain('Cat');
    });

    it("links the page's title to its help, in a new tab", async () => {
        api.tags.mockResolvedValue({ matches: [], descendants: [] });

        await open('/admin?section=tags&page=list');
        const help = element.querySelector<HTMLAnchorElement>('.admin-head h2 a')!;

        expect(help.getAttribute('href')).toBe('help?page=administration%2Ftags.md#all-tags');
        expect(help.target).toBe('_blank');
    });

    it('still opens from its earlier address', async () => {
        await open('/config?section=tags');

        expect(url()).toBe('/admin?section=tags');
        expect(eyebrow()).toBe('Tags');
    });

    it('opens a sub-page that moved from its earlier address, in place of it', async () => {
        await open('/admin?section=system&page=streams', { sfeFromLibrary: true });

        expect(url()).toBe('/admin?section=playback&page=streams');
        expect(heading()).toBe('Video streams');
        expect(element.querySelector('sfe-video-streams')).not.toBeNull();
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));

        await open('/admin?section=playback&page=settings');
        expect(url()).toBe('/admin?section=playback');
        expect(heading()).toBe('Player');
    });

    it('describes the sub-page shown, the section when it has a single one', async () => {
        const system = ADMIN_SECTIONS.find((s) => s.id === 'system')!;
        await open('/admin?section=system&page=maintenance');
        expect(element.querySelector('.admin-head p')!.textContent).toBe(
            system.subpages.find((p) => p.id === 'maintenance')!.description,
        );

        await open('/admin?section=thumbnails');
        expect(element.querySelector('.admin-head p')!.textContent).toBe(
            ADMIN_SECTIONS.find((s) => s.id === 'thumbnails')!.description,
        );
    });

    it('moves between sections and sub-pages, keeping "back" to where it was opened from', async () => {
        await open('/admin', { sfeFromLibrary: true });

        navItem('Background tasks').click();
        await settle();
        expect(heading()).toBe('Tasks');
        expect(url()).toBe('/admin?section=tasks');

        subItem('History').click();
        await settle();
        expect(heading()).toBe('History');
        expect(url()).toBe('/admin?section=tasks&page=history');
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));

        subItem('Tasks').click();
        await settle();
        expect(url()).toBe('/admin?section=tasks');

        const back = vi.spyOn(history, 'back').mockImplementation(() => {});
        element.querySelector<HTMLButtonElement>('[aria-label="Back to the library"]')!.click();
        expect(back).toHaveBeenCalled();
    });

    it('keeps the space from one sub-page of Spaces & accounts to the other, not elsewhere', async () => {
        await open('/admin?section=access&page=groups&space=2');
        expect(heading()).toBe('Groups');
        expect(element.querySelector('sfe-space-part')).not.toBeNull();

        const search = (name: string) => new URL(subItem(name).href).search;
        expect(search('Visitors')).toBe('?section=access&page=visitors&space=2');
        expect(search('Spaces')).toBe('?section=access&space=2');
        expect(new URL(navItem('Logs').href).search).toBe('?section=logs');

        await open('/admin?section=access&page=folders');
        expect(search('Accounts')).toBe('?section=access&page=accounts');
    });

    it('follows the sections and sub-pages in its breadcrumbs, which lead back up', async () => {
        await open('/admin?section=account', { sfeFromLibrary: true });
        expect(crumbs()).toEqual(['Administration', 'Account', 'My account', 'Settings']);
        expect(element.querySelector('.admin-crumbs [aria-current=page]')!.textContent).toBe('Settings');

        navItem('Background tasks').click();
        await settle();
        subItem('History').click();
        await settle();
        expect(crumbs()).toEqual(['Administration', 'Server', 'Background tasks', 'History']);

        element.querySelector<HTMLAnchorElement>('.admin-crumbs li:nth-child(3) a')!.click();
        await settle();
        expect(url()).toBe('/admin?section=tasks');
        expect(crumbs()).toEqual(['Administration', 'Server', 'Background tasks', 'Tasks']);
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));

        const scroll = vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(() => {});
        element.querySelector<HTMLAnchorElement>('.admin-crumbs li:nth-child(2) a')!.click();
        await settle();
        expect(url()).toBe('/admin#admin-group-server');
        expect(heading()).toBe('Administration');
        expect(scroll.mock.contexts[0]).toBe(element.querySelector('#admin-group-server'));
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));

        navItem('Logs').click();
        await settle();
        element.querySelector<HTMLAnchorElement>('.admin-crumbs li:first-child a')!.click();
        await settle();
        expect(url()).toBe('/admin');
        expect(element.querySelector('.admin-overview')).not.toBeNull();
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));
    });

    it('goes to the folder browsed last when not opened from the listing page', async () => {
        TestBed.inject(ListingStore).route.set({ path: 'Movies', q: '', sort: 'size', desc: true });
        await open('/admin');
        const back = vi.spyOn(history, 'back');

        element.querySelector<HTMLButtonElement>('[aria-label="Back to the library"]')!.click();
        await settle();

        expect(back).not.toHaveBeenCalled();
        expect(url()).toBe('/?path=Movies&sort=size&desc=1');
    });

    it('lists the sections on a page of their own on phones, a section showing its sub-pages as chips', async () => {
        setMediaQuery('(max-width: 760px)', true);
        await open('/admin', { sfeFromLibrary: true });

        expect(element.querySelector('.admin-head')).toBeNull();
        expect(element.querySelector('.admin-savebar')).toBeNull();
        expect(element.querySelector('[aria-current]')).toBeNull();
        expect(subItems()).toHaveLength(0);
        expect(navItem('Tags').querySelector('.admin-nav-description')!.textContent).toBe(
            ADMIN_SECTIONS.find((s) => s.id === 'tags')!.description,
        );

        navItem('Duplicates & moves').click();
        await settle();
        expect(heading()).toBe('Duplicates');
        expect(element.querySelector('.admin-nav')).toBeNull();
        expect(url()).toBe('/admin?section=tracking');
        expect(chips().map((c) => c.textContent!.trim())).toEqual([
            'Duplicates',
            'Similar videos',
            'Similar pictures',
            'Moved files',
            'Settings',
        ]);
        chips()
            .find((c) => c.textContent!.trim() === 'Settings')!
            .click();
        await settle();
        expect(url()).toBe('/admin?section=tracking&page=settings');
        expect(TestBed.inject(Location).getState()).toEqual(
            expect.objectContaining({ sfeFromLibrary: true, sfeFromList: true }),
        );

        const back = vi.spyOn(history, 'back').mockImplementation(() => {});
        element.querySelector<HTMLButtonElement>('[aria-label="Back to the sections"]')!.click();
        expect(back).toHaveBeenCalled();
    });

    it('goes from a section opened by its address to the list of sections on phones', async () => {
        setMediaQuery('(max-width: 760px)', true);
        await open('/admin?section=system');
        const back = vi.spyOn(history, 'back');

        element.querySelector<HTMLButtonElement>('[aria-label="Back to the sections"]')!.click();
        await settle();

        expect(back).not.toHaveBeenCalled();
        expect(url()).toBe('/admin');
        expect(element.querySelector('.admin-nav')).not.toBeNull();
        element.querySelector<HTMLButtonElement>('[aria-label="Back to the library"]')!.click();
        await settle();
        expect(url()).toBe('/');
    });

    it('goes from its breadcrumbs back to the list of sections on phones', async () => {
        setMediaQuery('(max-width: 760px)', true);
        await open('/admin', { sfeFromLibrary: true });
        expect(element.querySelector('.admin-crumbs')).toBeNull();

        navItem('Duplicates & moves').click();
        await settle();
        chips()
            .find((c) => c.textContent!.trim() === 'Moved files')!
            .click();
        await settle();
        expect(crumbs()).toEqual(['Administration', 'Library', 'Duplicates & moves', 'Moved files']);

        const back = vi.spyOn(history, 'back').mockImplementation(() => {});
        element.querySelector<HTMLButtonElement>('.admin-crumbs button')!.click();
        expect(back).toHaveBeenCalled();
    });

    it('moves between the chips with the arrow keys on phones, wrapping around', async () => {
        setMediaQuery('(max-width: 760px)', true);
        await open('/admin?section=tracking');
        const press = async (key: string) => {
            element
                .querySelector('[role=tablist]')!
                .dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
            await settle();
        };

        await press('ArrowLeft');
        expect(selectedChip().textContent!.trim()).toBe('Settings');
        await press('ArrowRight');
        expect(selectedChip().textContent!.trim()).toBe('Duplicates');
        await press('End');
        expect(selectedChip().textContent!.trim()).toBe('Settings');
        await press('Home');
        expect(selectedChip().textContent!.trim()).toBe('Duplicates');
        expect(document.activeElement).toBe(selectedChip());
    });

    it('counts the running tasks on their sub-page, and shows the trickplay activity from its card', async () => {
        const running: TaskInfo = {
            task: 'thumbnails',
            state: 'running',
            path: null,
            startedAt: null,
            progress: null,
            detail: '',
            canStart: false,
            canCancel: true,
            canSchedule: false,
            automaticNextRun: null,
            automaticEvery: null,
            lastRun: null,
        };
        api.tasks.mockResolvedValue({
            tasks: [{ ...running, task: 'trickplay', state: 'idle', canStart: true, canSchedule: true }, running],
            schedules: [],
            serverTime: '',
            timeZone: 'UTC',
            logRetentionDays: 30,
        });
        api.taskRuns.mockResolvedValue({ runs: [], next: null });
        api.trickplayActivity.mockResolvedValue({
            status: {
                state: 'idle',
                checked: 0,
                generated: 0,
                failed: 0,
                queued: 0,
                pending: 0,
                discovering: false,
                current: [],
                lastPassFinished: null,
            },
            running: [],
            queued: [],
            pending: [],
            recent: [],
        });
        await open('/admin?section=tasks');

        expect(currentSubItem().querySelector('.tracking-badge')!.textContent).toBe('1');

        element.querySelector<HTMLButtonElement>('.task-card [aria-label=Details]')!.click();
        await settle();

        expect(eyebrow()).toBe('Trickplay');
        expect(currentSubItem().textContent!.trim()).toBe('Activity');
        expect(element.querySelector('.trickplay-activity')!.textContent).toContain('Waiting.');
    });
});

describe('AdminPageComponent opened directly', () => {
    it("loads the configuration, and says when the server can't be reached", async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: adminPageProviders(api) });
        api.config.mockRejectedValue(new ApiError(0, 'The server is not reachable'));
        harness = await RouterTestingHarness.create();
        element = harness.fixture.nativeElement;

        await open('/admin');

        expect(api.config).toHaveBeenCalled();
        expect(element.querySelector('sfe-empty-state')!.textContent).toContain('The server is not reachable');
        expect(element.querySelector('.admin-nav')).toBeNull();
    });
});

describe('Interface › Appearance', () => {
    it("picks this browser's theme next to the default one, right away and without saving", async () => {
        await setUp({ theme: 'dark' });
        await open('/admin?section=interface&page=appearance');
        const theme = element.querySelector<HTMLSelectElement>('#browser-theme')!;

        expect(theme.value).toBe('');
        expect(element.querySelector('#setting-appearance-theme')).not.toBeNull();
        theme.value = 'light';
        theme.dispatchEvent(new Event('change'));
        await settle();

        expect(document.documentElement.dataset['theme']).toBe('light');
        expect(localStorage.getItem('sfe.theme')).toBe('light');
        expect(element.querySelector('.admin-savebar')!.classList).not.toContain('changed');
    });
});

describe('SystemSectionComponent', () => {
    it('shows the version, with the commit when known', async () => {
        await setUp({ version: '1.2.3', commit: 'abc1234' });
        await open('/admin?section=system');

        expect(element.querySelector('.system-facts')!.textContent).toContain('SFE 1.2.3');
        expect(element.querySelector('.system-facts code')!.textContent).toBe('abc1234');
        expect(element.querySelector<HTMLAnchorElement>('a[href="api/docs"]')).not.toBeNull();
        // Backups are on Maintenance.
        expect(element.querySelector('a[href="api/v1/system/backup"]')).toBeNull();
    });

    it("says the server's mode and what it means", async () => {
        await setUp({ mode: 'external', rights: [Rights.apiDocs] });
        await open('/admin?section=system');

        const mode = element.querySelector<HTMLElement>('.system-mode')!;
        expect(mode.dataset['mode']).toBe('external');
        expect(mode.querySelector('.mode-badge')!.textContent).toBe('External');
        expect(mode.textContent).toContain('other devices open SFE');
    });

    it('offers a backup of the databases and configuration files to those with the right', async () => {
        await setUp();
        await open('/admin?section=system&page=maintenance');
        const link = element.querySelector<HTMLAnchorElement>('a[href="api/v1/system/backup"]');
        expect(link?.hasAttribute('download')).toBe(true);
        expect(link?.title).toContain('backup');

        TestBed.resetTestingModule();
        await setUp({ rights: [Rights.apiDocs] });
        await open('/admin?section=system&page=maintenance');
        expect(element.querySelector('a[href="api/v1/system/backup"]')).toBeNull();
    });
});

describe('showChip (phones: the line of sub-page chips)', () => {
    /** A strip from 0 to 300 px scrolled to `scrollLeft`, and a chip at `left`–`right` on the screen. */
    function strip(left: number, right: number, scrollLeft = 0) {
        const line = document.createElement('div');
        const chip = document.createElement('button');
        line.append(chip);
        line.scrollLeft = scrollLeft;
        line.getBoundingClientRect = () => ({ left: 0, right: 300 }) as DOMRect;
        chip.getBoundingClientRect = () => ({ left, right }) as DOMRect;
        return { line, chip };
    }

    it('scrolls the chip shown into view, with room beside it, and leaves one in view alone', () => {
        const after = strip(320, 400);
        showChip(after.chip);
        expect(after.line.scrollLeft).toBe(112);

        const before = strip(-50, 40, 200);
        showChip(before.chip);
        expect(before.line.scrollLeft).toBe(138);

        const shown = strip(20, 120, 30);
        showChip(shown.chip);
        expect(shown.line.scrollLeft).toBe(30);
    });
});
