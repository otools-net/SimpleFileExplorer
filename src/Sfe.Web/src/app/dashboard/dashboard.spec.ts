import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Api } from '../core/api/api.service';
import { ClientConfig } from '../core/models/config.models';
import { Rights } from '../core/rights';
import { SettingState, SettingsView } from '../core/models/setting.models';
import { ALL_RIGHTS, ApiMock, fakeConfig, limitedConfig, mockApi, settle } from '../../testing/fakes';
import { HomeFolder, QuickLink } from '../library/library.models';
import { DashboardPageComponent } from './dashboard-page.component';
import { arrangeLayout, DEFAULT_LAYOUT } from './dashboard-layout';
import { resetStartPage, startPage, takeStartConfig } from './start-page';

@Component({ selector: 'sfe-listing-stand-in', template: '', changeDetection: ChangeDetectionStrategy.OnPush })
class ListingStandInComponent {}

const HOME: HomeFolder = {
    path: 'Homes/tom',
    name: 'tom',
    exists: true,
    chosen: true,
    group: null,
    groupPath: null,
};

const LINKS: QuickLink[] = [
    { path: 'Photos', name: 'Photos', kind: 'directory', extension: null, exists: true },
    { path: 'Docs/plan.pdf', name: 'plan.pdf', kind: 'file', extension: 'pdf', exists: true },
    { path: 'Gone', name: 'Gone', kind: 'directory', extension: null, exists: false },
];

const VIEW: SettingsView = { values: {}, customized: false };
const STATE: SettingState = {
    scope: 'user',
    source: 'tenant',
    editable: true,
    lockable: false,
    locked: false,
    lockedBy: null,
    inherited: '',
};

describe('dashboard', () => {
    let api: ApiMock;

    function setUp(config: ClientConfig): void {
        api = mockApi();
        api.config.mockResolvedValue(config);
        api.homeFolder.mockResolvedValue(HOME);
        api.quickLinks.mockResolvedValue(LINKS);
        api.recentFiles.mockResolvedValue([]);
        api.continueList.mockResolvedValue({ items: [] });
        api.activity.mockResolvedValue({ items: [], next: null });
        api.onThisDay.mockResolvedValue({ month: 12, day: 6, years: [] });
        api.search.mockResolvedValue({
            query: 'fav:yes',
            path: '',
            items: [],
            limit: 10,
            hasMore: false,
            next: null,
            total: 0,
            totalCapped: false,
        });
        api.storage.mockResolvedValue({ reported: true, used: 90, total: 100, free: 10 });
        api.uploads.mockResolvedValue([]);
        api.scanStatus.mockResolvedValue({
            state: 'idle',
            path: null,
            startedAt: null,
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
        api.tasks.mockResolvedValue({
            tasks: [],
            schedules: [],
            serverTime: '',
            timeZone: 'UTC',
            logRetentionDays: 30,
        });
        api.keepAlive.mockResolvedValue({ mode: 'off', intervalSeconds: 60, method: 'list', folders: [] });
        api.browse.mockResolvedValue({
            path: '',
            name: '',
            parentPath: null,
            items: [],
            offset: 0,
            limit: 13,
            total: 0,
            directoryCount: 0,
            fileCount: 0,
        });
        api.tagSidebar.mockResolvedValue({ popular: [], searched: [], viewed: [], lucky: [], historyEnabled: true });
        TestBed.configureTestingModule({
            providers: [
                { provide: Api, useValue: api },
                provideRouter([
                    { path: '', component: ListingStandInComponent, canActivate: [startPage] },
                    { path: 'dashboard', component: DashboardPageComponent },
                ]),
            ],
        });
    }

    /** Opens `url` as the app's first navigation, from a fresh history entry unless `inApp`. */
    async function openFirst(url: string, inApp = false): Promise<string> {
        resetStartPage(inApp);
        const router = TestBed.inject(Router);
        await router.navigateByUrl(url);
        await settle();
        return router.url;
    }

    afterEach(() => {
        resetStartPage(true);
        TestBed.resetTestingModule();
    });

    describe('layout', () => {
        const can = (rights: string[]) => (right: string) => rights.includes(right);

        it('puts the default widgets in their columns for whoever may see them', () => {
            const config = fakeConfig({ connections: { levels: ['account'], kinds: [] } });
            const all = arrangeLayout(DEFAULT_LAYOUT, can(ALL_RIGHTS), config);
            expect(all[1].map((widget) => widget.id)).toEqual([
                'continue',
                'onThisDay',
                'recent',
                'favourites',
                'storage',
                'uploads',
                'connections',
                'tags',
                'tasks',
                'keepAlive',
            ]);

            const columns = arrangeLayout(DEFAULT_LAYOUT, can(ALL_RIGHTS));
            expect(columns.map((column) => column.map((widget) => widget.id))).toEqual([
                ['files', 'places', 'searches', 'recentlyAdded', 'notifications', 'scan'],
                ['continue', 'onThisDay', 'recent', 'favourites', 'storage', 'uploads', 'tags', 'tasks', 'keepAlive'],
            ]);
        });

        it('leaves out unknown widgets, those the session may not see, and repeats', () => {
            const layout = { columns: [['later', 'places', 'storage'], ['places'], ['storage']] };
            const columns = arrangeLayout(layout, can([Rights.quickLinks]));
            expect(columns.map((column) => column.map((widget) => widget.id))).toEqual([['places'], []]);
        });

        it('puts the columns beyond the last one at its end', () => {
            const columns = arrangeLayout({ columns: [[], [], ['storage', 'places']] }, can(ALL_RIGHTS));
            expect(columns.map((column) => column.map((widget) => widget.id))).toEqual([[], ['storage', 'places']]);
        });
    });

    describe('start page', () => {
        it('opens the dashboard at the address alone', async () => {
            setUp(fakeConfig({ startPage: 'dashboard' }));
            expect(await openFirst('/')).toBe('/dashboard');
            expect(api.config).toHaveBeenCalledTimes(1);
        });

        it('opens the home folder when chosen', async () => {
            setUp(fakeConfig({ startPage: 'home' }));
            expect(await openFirst('/')).toBe('/?path=Homes%2Ftom');
        });

        it('opens the top of the library when the home folder is not there', async () => {
            setUp(fakeConfig({ startPage: 'home' }));
            api.homeFolder.mockResolvedValue({ ...HOME, exists: false });
            expect(await openFirst('/')).toBe('/');
        });

        it('keeps the top of the library, and hands the listing the configuration it loaded', async () => {
            setUp(fakeConfig({ startPage: 'root' }));
            expect(await openFirst('/')).toBe('/');
            expect(takeStartConfig()?.startPage).toBe('root');
            expect(takeStartConfig()).toBeNull();
        });

        it('keeps a folder, a reload of the app, and later navigations', async () => {
            setUp(fakeConfig({ startPage: 'dashboard' }));
            expect(await openFirst('/?path=Photos')).toBe('/?path=Photos');
            expect(await openFirst('/', true)).toBe('/');

            await TestBed.inject(Router).navigateByUrl('/dashboard');
            await TestBed.inject(Router).navigateByUrl('/');
            expect(TestBed.inject(Router).url).toBe('/');
            expect(api.config).not.toHaveBeenCalled();
        });
    });

    describe('page', () => {
        let harness: RouterTestingHarness;

        async function openDashboard(config: ClientConfig): Promise<HTMLElement> {
            setUp(config);
            harness = await RouterTestingHarness.create();
            await harness.navigateByUrl('/dashboard');
            const element = harness.routeNativeElement!;
            // The cards' code loads apart (a dynamic import each): until every card shows its content.
            await vi.waitFor(
                () => {
                    harness.detectChanges();
                    expect(element.querySelector('main.dashboard')).not.toBeNull();
                    expect(element.querySelector('.dashboard-card .spinner, .storage-widget .spinner')).toBeNull();
                },
                { timeout: 5000 },
            );
            return element;
        }

        const cards = (element: HTMLElement) =>
            [...element.querySelectorAll<HTMLElement>('.dashboard-card')].map((card) => card.dataset['widget']);

        it('shows the home folder, the quick links and the storage', async () => {
            const element = await openDashboard(fakeConfig());

            expect(cards(element)).toEqual([
                'files',
                'places',
                'searches',
                'recentlyAdded',
                'notifications',
                'scan',
                'continue',
                'onThisDay',
                'recent',
                'favourites',
                'storage',
                'uploads',
                'tags',
                'tasks',
                'keepAlive',
            ]);
            const places = element.querySelector('[data-widget="places"]')!;
            expect([...places.querySelectorAll('.quick-link-name')].map((name) => name.textContent)).toEqual([
                'Home',
                'Photos',
                'plan.pdf',
                'Gone',
            ]);
            const hrefs = [...places.querySelectorAll('a')].map((link) => link.getAttribute('href'));
            expect(hrefs).toEqual(['/?path=Homes%2Ftom', '/?path=Photos', '/?path=Docs', '/?path=Gone']);
            expect(places.querySelector('[data-quick-link="Gone"]')!.classList).toContain('missing');

            const storage = element.querySelector('[data-widget="storage"] .storage-bar')!;
            expect(storage.classList).toContain('nearly-full');
            expect(api.storage).toHaveBeenCalledWith(null, '');
            expect(document.title).toBe('Dashboard – SFE');
        });

        it('shows only the cards the account may use', async () => {
            const element = await openDashboard(limitedConfig([Rights.browse]));
            expect(cards(element)).toEqual(['files', 'notifications', 'onThisDay', 'storage']);
            expect(element.querySelector('a[href="/admin"]')).toBeNull();
        });

        it('says when there is nothing to show', async () => {
            const element = await openDashboard(limitedConfig([]));
            expect(cards(element)).toEqual([]);
            expect(element.querySelector('.empty')!.textContent).toContain('Nothing to show here');
        });

        describe('arranging', () => {
            const click = async (element: Element, selector: string) => {
                (element.querySelector(selector) as HTMLButtonElement).click();
                harness.detectChanges();
                await settle();
                harness.detectChanges();
            };
            const button = (element: HTMLElement, label: string) =>
                [...element.querySelectorAll<HTMLButtonElement>('.dashboard-arrange-actions button')].find(
                    (one) => one.textContent!.trim() === label,
                )!;

            it('shows the layout saved, ids it does not know left out', async () => {
                const element = await openDashboard(fakeConfig({ dashboard: 'storage,later|files' }));
                expect(cards(element)).toEqual(['storage', 'files']);
            });

            it("moves, removes and adds cards, then saves them as the account's layout", async () => {
                const element = await openDashboard(fakeConfig({ dashboard: 'storage,places|files' }));
                api.savePreferenceChanges.mockResolvedValue(VIEW);
                api.config.mockResolvedValue(fakeConfig({ dashboard: 'files|places,later' }));

                await click(element, '.dashboard-arrange-open');
                await click(element, '[data-widget="storage"] [data-move="down"]');
                expect(cards(element)).toEqual(['places', 'storage', 'files']);
                await click(element, '[data-widget="storage"] [data-move="remove"]');
                await click(element, '[data-widget="places"] [data-move="across"]');
                expect(cards(element)).toEqual(['places', 'files']);
                await click(element, '[data-add="recent"]');
                expect(cards(element)).toEqual(['recent', 'places', 'files']);
                expect(element.querySelector('[data-add="recent"]')).toBeNull();

                button(element, 'Save').click();
                await vi.waitFor(() => {
                    harness.detectChanges();
                    expect(element.querySelector('.dashboard-arrange')).toBeNull();
                });
                expect(api.savePreferenceChanges).toHaveBeenCalledWith({
                    values: { 'browse.dashboard': 'recent|places,files' },
                });
                expect(cards(element)).toEqual(['files', 'places']);
            });

            it("saves the space's default, the administrator's own following it", async () => {
                const element = await openDashboard(fakeConfig({ dashboard: 'files|storage' }));
                api.saveSettingChanges.mockResolvedValue(VIEW);
                api.savePreferenceChanges.mockResolvedValue(VIEW);
                api.config.mockResolvedValue(fakeConfig({ dashboard: 'storage|files' }));

                await click(element, '.dashboard-arrange-open');
                await click(element, '[data-widget="files"] [data-move="across"]');
                button(element, 'Save for the space').click();
                await vi.waitFor(() => expect(api.savePreferenceChanges).toHaveBeenCalled());

                const values = { values: { 'browse.dashboard': '|files,storage' } };
                expect(api.saveSettingChanges).toHaveBeenCalledWith(values, 'tenant');
                expect(api.savePreferenceChanges).toHaveBeenCalledWith(values);
            });

            it("forgets the account's layout by saving the one it inherits", async () => {
                const element = await openDashboard(fakeConfig({ dashboard: 'files|storage' }));
                api.preferences.mockResolvedValue({
                    values: {},
                    customized: true,
                    keys: { 'browse.dashboard': { ...STATE, inherited: 'scan|tasks' } },
                });
                api.savePreferenceChanges.mockResolvedValue(VIEW);
                api.config.mockResolvedValue(fakeConfig({ dashboard: 'scan|tasks' }));

                await click(element, '.dashboard-arrange-open');
                button(element, "Use the space's layout").click();
                await vi.waitFor(() => {
                    harness.detectChanges();
                    expect(cards(element)).toEqual(['scan', 'tasks']);
                });
                expect(api.savePreferenceChanges).toHaveBeenCalledWith({
                    values: { 'browse.dashboard': 'scan|tasks' },
                });
            });

            it('is offered only to accounts that may save a layout', async () => {
                const element = await openDashboard(limitedConfig([Rights.browse]));
                expect(element.querySelector('.dashboard-arrange-open')).toBeNull();
            });

            it('keeps the layout when cancelled', async () => {
                const element = await openDashboard(fakeConfig({ dashboard: 'files|storage' }));
                await click(element, '.dashboard-arrange-open');
                await click(element, '[data-widget="files"] [data-move="remove"]');
                await click(element, '[data-arrange="cancel"]');
                expect(cards(element)).toEqual(['files', 'storage']);
                expect(api.savePreferenceChanges).not.toHaveBeenCalled();
            });
        });
    });
});
