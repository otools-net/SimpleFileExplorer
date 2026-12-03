import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ApiError } from '../core/api/api.service';
import { ClientConfig } from '../core/models/config.models';
import { SettingLevel, SettingState, SettingsValues, SettingsView } from '../core/models/setting.models';
import { Rights } from '../core/rights';
import { ToastService } from '../core/feedback/toast.service';
import {
    ApiMock,
    buttonNamed,
    adminPageProviders,
    deferred,
    fakeConfig,
    loadConfig,
    mockApi,
    setMediaQuery,
    settingsValues,
    settle,
    type,
} from '../../testing/fakes';
import { setValue } from '../settings/settings-schema';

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

const heading = () => element.querySelector('.admin-head h2')!.textContent;

afterEach(() => vi.restoreAllMocks());

describe('AdminPageComponent by rights and levels', () => {
    const alice = {
        id: 2,
        userName: 'alice',
        displayName: null,
        kind: 'user' as const,
        isServerAdmin: false,
        local: true,
    };

    /** The settings of a level with the state of some keys (the others editable, from the configuration). */
    function view(
        level: SettingLevel,
        states: Record<string, Partial<SettingState>> = {},
        values: SettingsValues = {},
    ): SettingsView {
        const keys: Record<string, SettingState> = {};
        for (const [key, state] of Object.entries(states))
            keys[key] = {
                scope: 'user',
                source: 'environment',
                editable: true,
                lockable: false,
                locked: false,
                lockedBy: null,
                inherited: null,
                ...state,
            };
        return { values: { ...settingsValues(), ...values }, customized: false, level, keys };
    }

    it('shows only the sections the session has rights for', async () => {
        await setUp({ rights: [Rights.browse, Rights.ownPassword], user: alice });
        await open('/admin');

        expect(
            [...element.querySelectorAll('.admin-nav > ul > li > a')].map((a) => a.querySelector('span')!.textContent),
        ).toEqual(['My account']);
        // Its password and second step at sign-in: two sub-pages, the first one open.
        expect(heading()).toBe('Password');
        expect(element.querySelector('#password-current')).not.toBeNull();
    });

    it('says there is nothing to administer without any such right', async () => {
        await setUp({ rights: [Rights.browse, Rights.viewFiles], user: null });
        await open('/admin');

        expect(element.querySelector('sfe-empty-state')!.textContent).toContain('Nothing to administer');
        expect(element.querySelector('.admin-nav')).toBeNull();
    });

    it("shows a section's settings to whoever has its right, without the level choice", async () => {
        await setUp({ rights: [Rights.browse, Rights.playbackSettings], user: alice });
        api.settings.mockResolvedValue(view('tenant'));
        await open('/admin');

        expect(heading()).toBe('Player');
        expect(element.querySelector('.settings-level')).toBeNull();
        expect(api.settings).toHaveBeenCalledWith('tenant');
    });

    it("lets server administrators edit the library's settings or the server's", async () => {
        await setUp();
        api.settings.mockImplementation(async (level) => view(level ?? 'server'));
        await open('/admin?section=playback');
        const tabs = () => [...element.querySelectorAll<HTMLButtonElement>('.settings-level [role=tab]')];

        expect(element.querySelector('.settings-level')!.getAttribute('role')).toBe('tablist');
        expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['true', 'false']);
        expect(tabs()[0].textContent).toContain('This space (Library)');
        expect(element.querySelector('sfe-settings-panel')!.getAttribute('aria-labelledby')).toBe(
            'settings-level-tenant',
        );
        expect(api.settings).toHaveBeenLastCalledWith('tenant');

        tabs()[1].click();
        await settle();

        expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['false', 'true']);
        expect(api.settings).toHaveBeenLastCalledWith('server');
        expect(localStorage.getItem('sfe.settings.level')).toBe('server');

        tabs()[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
        await settle();

        expect(tabs()[0].getAttribute('aria-selected')).toBe('true');
        expect(document.activeElement).toBe(tabs()[0]);
        expect(api.settings).toHaveBeenLastCalledWith('tenant');
    });

    describe('changes of both levels', () => {
        const seek = () => element.querySelector<HTMLInputElement>('#setting-player-seekSeconds')!;
        const levelTab = (level: SettingLevel) => element.querySelector<HTMLButtonElement>(`#settings-level-${level}`)!;
        const marked = (level: SettingLevel) => levelTab(level).querySelector('.admin-mark') !== null;
        const status = () => element.querySelector('.admin-savebar-status')!.textContent;
        const fieldError = () => seek().closest('.field')!.querySelector('.field-error')?.textContent ?? null;
        /** The settings with the seek step at `seconds`. */
        const seekOf = (seconds: number) => {
            const values = structuredClone(settingsValues());
            setValue(values, 'player.seekSeconds', seconds);
            return values;
        };
        let views: Record<'server' | 'tenant', SettingsView>;

        async function edit(seconds: string): Promise<void> {
            type(seek(), seconds);
            await settle();
        }

        async function show(level: SettingLevel): Promise<void> {
            levelTab(level).click();
            await settle();
        }

        beforeEach(async () => {
            await setUp();
            views = { server: view('server', {}, seekOf(10)), tenant: view('tenant', {}, seekOf(12)) };
            api.settings.mockImplementation(async (level) => views[level as 'server' | 'tenant']);
            api.saveSettingChanges.mockImplementation(async (_, level) => views[level as 'server' | 'tenant']);
            await open('/admin?section=playback');
        });

        it("keeps a level's changes while the other shows, without asking, and loads it again on return", async () => {
            const ask = vi.spyOn(window, 'confirm');
            await edit('20');

            await show('server');
            expect(ask).not.toHaveBeenCalled();
            expect(seek().value).toBe('10');
            expect(marked('tenant')).toBe(true);
            expect(marked('server')).toBe(false);
            expect(status()).toBe('Not saved yet in This space');

            // The space's settings changed meanwhile (another level's save): the change goes over the new ones.
            api.settings.mockClear();
            views.tenant = view('tenant', {}, seekOf(14));
            await show('tenant');

            expect(api.settings).toHaveBeenCalledWith('tenant');
            expect(seek().value).toBe('20');
            expect(status()).toBe('Not saved yet: Playback › Player');
            expect(api.saveSettingChanges).not.toHaveBeenCalled();
        });

        it("forgets a level's kept changes once it shows them unchanged", async () => {
            await edit('20');
            await show('server');
            await show('tenant');
            await edit('12');
            await show('server');

            expect(marked('tenant')).toBe(false);
            expect(buttonNamed(element, 'Save')!.disabled).toBe(true);
        });

        it("saves the changes of both levels in one go, the server's first, sending only what changed", async () => {
            await edit('20');
            await show('server');
            await edit('15');
            expect(status()).toBe('Not saved yet: Playback › Player; also in This space');

            buttonNamed(element, 'Save')!.click();
            await settle();

            expect(api.saveSettingChanges.mock.calls).toEqual([
                [{ values: { 'player.seekSeconds': 15 }, lock: [], unlock: [] }, 'server'],
                [{ values: { 'player.seekSeconds': 20 }, lock: [], unlock: [] }, 'tenant'],
            ]);
            expect(levelTab('server').getAttribute('aria-selected')).toBe('true');
            expect(marked('server') || marked('tenant')).toBe(false);
            expect(buttonNamed(element, 'Save')!.disabled).toBe(true);
        });

        it(
            'shows the level whose values are refused, with its errors and changes; ' +
                'the one saved before stays saved',
            async () => {
                const toast = vi.spyOn(TestBed.inject(ToastService), 'warning');
                api.saveSettingChanges.mockImplementation(async (_, level) => {
                    if (level === 'tenant')
                        throw new ApiError(400, 'x', { 'player.seekSeconds': ['Too long a step.'] });
                    return views.server;
                });
                await edit('20');
                await show('server');
                await edit('15');

                buttonNamed(element, 'Save')!.click();
                await settle();

                expect(levelTab('tenant').getAttribute('aria-selected')).toBe('true');
                expect(seek().value).toBe('20');
                expect(fieldError()).toBe('Too long a step.');
                expect(marked('server')).toBe(false);
                expect(marked('tenant')).toBe(true);
                expect(toast).toHaveBeenCalledWith(
                    'Settings of the whole server saved. Those of this space need fixing.',
                );
            },
        );

        it('checks the numbers of the other level before sending anything, and shows them', async () => {
            await edit('2.5');
            await show('server');
            await edit('15');

            buttonNamed(element, 'Save')!.click();
            await settle();

            expect(api.saveSettingChanges).not.toHaveBeenCalled();
            expect(levelTab('tenant').getAttribute('aria-selected')).toBe('true');
            expect(fieldError()).toBe('Enter a whole number.');
            expect(marked('server')).toBe(true);
        });

        it('drops a kept change the level can no longer make (locked above meanwhile)', async () => {
            await edit('20');
            await show('server');
            views.tenant = view(
                'tenant',
                { 'player.seekSeconds': { editable: false, lockedBy: 'server' } },
                seekOf(10),
            );
            await show('tenant');

            expect(seek().value).toBe('10');
            expect(seek().disabled).toBe(true);
            expect(marked('tenant')).toBe(false);
            expect(buttonNamed(element, 'Save')!.disabled).toBe(true);
        });

        it('keeps a kept lock only where the level can still lock', async () => {
            views.tenant = view('tenant', { 'player.loop': { lockable: true } }, seekOf(12));
            await show('server');
            await show('tenant');
            element.querySelector<HTMLInputElement>('.settings-show-all input')!.click();
            await settle();
            const lock = () =>
                element
                    .querySelector('#setting-player-loop')!
                    .closest('.setting-check')!
                    .querySelector<HTMLInputElement>('.setting-lock input');
            lock()!.click();
            await settle();
            await show('server');
            await show('tenant');
            expect(lock()!.checked).toBe(true);

            await show('server');
            views.tenant = view('tenant', { 'player.loop': { lockable: false } }, seekOf(12));
            await show('tenant');
            expect(lock()).toBeNull();
            expect(marked('tenant')).toBe(false);
        });

        it('discards the changes of both levels', async () => {
            await edit('20');
            await show('server');
            await edit('15');

            buttonNamed(element, 'Discard')!.click();
            await settle();
            expect(seek().value).toBe('10');
            await show('tenant');

            expect(seek().value).toBe('12');
            expect(marked('server') || marked('tenant')).toBe(false);
            expect(buttonNamed(element, 'Save')!.disabled).toBe(true);
        });

        it('asks before leaving while only the hidden level has changes', async () => {
            await edit('20');
            await show('server');
            const unload = new Event('beforeunload', { cancelable: true });

            window.dispatchEvent(unload);

            expect(unload.defaultPrevented).toBe(true);
        });

        it("ignores a level's answer coming after another level was picked", async () => {
            const late = deferred<SettingsView>();
            api.settings.mockImplementation((level) =>
                level === 'server' ? late.promise : Promise.resolve(views.tenant),
            );
            await show('server');
            await show('tenant');

            late.resolve(views.server);
            await settle();

            expect(levelTab('tenant').getAttribute('aria-selected')).toBe('true');
            expect(seek().value).toBe('12');
        });
    });

    it('greys out a setting only the other mode uses, saying why', async () => {
        await setUp({ mode: 'external' });
        api.settings.mockResolvedValue(view('server', {}));
        await open('/admin?section=system&page=startup');

        const fast = element.querySelector<HTMLInputElement>('#setting-fastSignIn')!;
        expect(fast.disabled).toBe(true);
        expect(fast.closest('.setting-check')!.querySelector('.setting-lock-note')!.textContent).toContain(
            'Only in Local mode: this server is in External mode.',
        );
        expect(element.querySelector<HTMLInputElement>('#setting-openBrowser')!.disabled).toBe(false);

        TestBed.resetTestingModule();
        await setUp({ mode: 'local' });
        api.settings.mockResolvedValue(view('server', {}));
        await open('/admin?section=system&page=startup');
        expect(element.querySelector<HTMLInputElement>('#setting-fastSignIn')!.disabled).toBe(false);
    });

    it('says why a setting cannot change at this level, and locks those it may', async () => {
        await setUp();
        api.settings.mockResolvedValue(
            view('tenant', {
                'player.seekSeconds': { editable: false, lockedBy: 'environment' },
                'player.loop': { lockable: true },
                dataServer: { scope: 'server', editable: false },
            }),
        );
        api.saveSettingChanges.mockResolvedValue(view('tenant', { 'player.loop': { lockable: true, locked: true } }));
        await open('/admin?section=playback&page=streaming');
        element.querySelector<HTMLInputElement>('.settings-show-all input')!.click();
        await settle();
        expect(element.querySelector('#setting-dataServer')!.closest('.field')!.textContent).toContain(
            'A setting of the whole server',
        );
        await open('/admin?section=playback');

        const seek = element.querySelector<HTMLInputElement>('#setting-player-seekSeconds')!;
        expect(seek.disabled).toBe(true);
        expect(seek.closest('.field')!.querySelector('.setting-lock-note')!.textContent).toContain(
            "server's configuration",
        );
        const lock = element
            .querySelector('#setting-player-loop')!
            .closest('.setting-check')!
            .querySelector<HTMLInputElement>('.setting-lock input')!;
        expect(element.querySelector('#setting-player-loop')!.closest('.setting-check')!.textContent).toContain(
            'Lock for users',
        );

        lock.click();
        await settle();
        expect(element.querySelector('.admin-savebar-status')!.textContent).toContain('Not saved yet');
        buttonNamed(element, 'Save')!.click();
        await settle();

        expect(api.saveSettingChanges).toHaveBeenCalledWith(
            { values: {}, lock: ['player.loop'], unlock: [] },
            'tenant',
        );
        expect(lock.checked).toBe(true);
        expect(element.querySelector('.admin-savebar-status')!.textContent).toBe("Following the server's settings");
    });
});
