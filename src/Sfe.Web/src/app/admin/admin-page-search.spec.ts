import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ClientConfig } from '../core/models/config.models';
import { Rights } from '../core/rights';
import {
    ApiMock,
    adminPageProviders,
    fakeConfig,
    loadConfig,
    mockApi,
    setMediaQuery,
    settle,
    type,
} from '../../testing/fakes';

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
/** The links of the sections in the sidebar. */
const navItem = (title: string) =>
    [...element.querySelectorAll<HTMLAnchorElement>('.admin-nav > ul > li > a')].find(
        (a) => a.querySelector('span')!.textContent === title,
    )!;

afterEach(() => vi.restoreAllMocks());

describe('AdminPageComponent search', () => {
    beforeEach(() => setUp());

    const box = () => element.querySelector<HTMLInputElement>('.admin-search input')!;
    const results = () => [...element.querySelectorAll<HTMLAnchorElement>('.admin-search-results a')];
    const titles = () => results().map((a) => a.querySelector('.admin-search-title')!.textContent!.trim());
    const count = () => element.querySelector('.admin-search-count')!.textContent!.trim();
    async function search(text: string): Promise<void> {
        type(box(), text);
        await settle();
    }
    async function press(key: string): Promise<void> {
        box().dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
        await settle();
    }

    it('lists the settings and pages found in place of the sections, the words marked', async () => {
        await open('/admin');

        await search('high RESOLUTION');

        expect(element.querySelector('.admin-nav h2')).toBeNull();
        expect(titles().slice(0, 3)).toEqual([
            'Mark high and low resolution',
            'Photos are high resolution from (pixels)',
            'Videos are high resolution from (pixels)',
        ]);
        expect(results()[0].querySelector('.admin-search-where')!.textContent).toBe(
            'Interface › Browsing › Resolution and duration',
        );
        expect([...results()[0].querySelectorAll('.admin-search-title mark')].map((m) => m.textContent)).toEqual([
            'high',
            'resolution',
        ]);
        expect(count()).toBe(`${results().length} found`);

        await search('nothing like this');
        expect(results()).toHaveLength(0);
        expect(count()).toBe('Nothing found');

        await press('Escape');
        expect(box().value).toBe('');
        expect(element.querySelector('.admin-search-results')).toBeNull();
        expect(navItem('Interface')).toBeDefined();
    });

    it('clears the search with its button, shown only while there is text', async () => {
        await open('/admin');
        const clear = () => element.querySelector<HTMLButtonElement>('.admin-search [aria-label="Clear the search"]');
        expect(clear()).toBeNull();

        await search('trickplay');
        clear()!.click();
        await settle();

        expect(box().value).toBe('');
        expect(document.activeElement).toBe(box());
        expect(element.querySelector('.admin-search-results')).toBeNull();
        expect(navItem('Interface')).toBeDefined();
        expect(clear()).toBeNull();
    });

    it('opens a setting found, in the full view when the simple one hides it, and focuses it', async () => {
        await open('/admin', { sfeFromLibrary: true });
        expect(localStorage.getItem('sfe.settings.showAll')).toBeNull();

        await search('largest');
        const largest = results().find(
            (a) => a.querySelector('.admin-search-where')!.textContent === 'Interface › Browsing › Listings',
        )!;
        largest.click();
        await settle();

        expect(url()).toBe('/admin?section=interface&page=browsing');
        expect(TestBed.inject(Location).getState()).toEqual(expect.objectContaining({ sfeFromLibrary: true }));
        const field = element.querySelector<HTMLInputElement>('#setting-browse-maxPageSize')!;
        expect(field.closest<HTMLElement>('.field')!.hidden).toBe(false);
        expect(document.activeElement).toBe(field);
        expect(field.closest('.field')!.classList).toContain('setting-found');
        // Shown for this once: the browser's choice is not changed.
        expect(localStorage.getItem('sfe.settings.showAll')).toBeNull();
        // The results stay, to open another one.
        expect(titles()).toContain('Largest page');
    });

    it('opens the first page found with Enter', async () => {
        await open('/admin');

        await search('similar');
        await press('Enter');

        expect(url()).toBe('/admin?section=tracking&page=similar');
        expect(heading()).toBe('Similar videos');
    });

    it('finds only in the sections the session has rights for', async () => {
        TestBed.resetTestingModule();
        await setUp({
            rights: [Rights.browse, Rights.ownPassword, Rights.ownPreferences],
            user: { id: 2, userName: 'alice', displayName: null, kind: 'user', isServerAdmin: false, local: true },
        });
        await open('/admin');

        await search('password');
        // Passkeys: "without your password" in its description.
        expect([...titles()].sort()).toEqual(['My account', 'Passkeys', 'Password']);
        await search('2fa');
        expect(titles()).toEqual(['Second step at sign-in']);
        await search('resolution');
        expect(results()).toHaveLength(0);
    });

    it('asks for no settings a user may not change (My account only: no refused request)', async () => {
        TestBed.resetTestingModule();
        await setUp({
            rights: [Rights.browse, Rights.ownPassword, Rights.ownPreferences],
            user: { id: 2, userName: 'alice', displayName: null, kind: 'user', isServerAdmin: false, local: true },
        });
        await open('/admin?section=account');

        expect(api.settings).not.toHaveBeenCalled();
        expect(heading()).toBe('Settings');
    });

    it('searches from the list of sections on phones', async () => {
        setMediaQuery('(max-width: 760px)', true);
        await open('/admin', { sfeFromLibrary: true });

        await search('trickplay');
        results()[0].click();
        await settle();

        expect(url()).toBe('/admin?section=trickplay');
        expect(TestBed.inject(Location).getState()).toEqual(
            expect.objectContaining({ sfeFromLibrary: true, sfeFromList: true }),
        );
    });
});
