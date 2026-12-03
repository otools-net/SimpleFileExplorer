import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ClientConfig } from '../core/models/config.models';
import { KeepAliveFolder, KeepAliveView } from './admin.models';
import { Rights } from '../core/rights';
import {
    ApiMock,
    buttonNamed,
    adminPageProviders,
    fakeConfig,
    loadConfig,
    mockApi,
    setMediaQuery,
    settle,
} from '../../testing/fakes';
import { visibleSections } from './admin-sections';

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
/** The section in the breadcrumbs when the page shown is one of its sub-pages. */
const eyebrow = () => element.querySelector('.admin-crumbs li:nth-child(3) a')?.textContent ?? null;

afterEach(() => vi.restoreAllMocks());

describe('KeepAliveStatusComponent', () => {
    const view = (overrides: Partial<KeepAliveView> = {}): KeepAliveView => ({
        mode: 'auto',
        intervalSeconds: 240,
        method: 'list',
        folders: [],
        ...overrides,
    });
    const folder = (overrides: Partial<KeepAliveFolder> = {}): KeepAliveFolder => ({
        path: '',
        isRoot: true,
        isNetwork: true,
        lastPing: '2026-10-22T10:00:00Z',
        durationMilliseconds: 14.4,
        error: null,
        failingSince: null,
        waiting: false,
        method: 'list',
        ...overrides,
    });
    const text = () => element.querySelector('.keep-alive-status')!.textContent!;

    it('says it is off, and pings the library folder now on request', async () => {
        await setUp();
        api.keepAlive.mockResolvedValue(view({ mode: 'off' }));
        api.pingKeepAlive.mockResolvedValue(view({ mode: 'off', folders: [folder({ isNetwork: false })] }));
        await open('/admin?section=keepAlive');

        expect(eyebrow()).toBe('Keep alive');
        expect(text()).toContain("Off: the library folder isn't pinged.");
        expect(text()).toContain('Ping now tries the library folder once.');

        buttonNamed(element, 'Ping now')!.click();
        await settle();

        expect(api.pingKeepAlive).toHaveBeenCalled();
        expect(element.querySelector('.keep-alive-name')!.textContent).toBe('Library folder');
        expect(element.querySelector('.keep-alive-network')!.textContent).toBe('Not on a network share');
        expect(element.querySelector('.keep-alive-detail')!.textContent).toContain('14 ms');
    });

    it('shows the folders pinged, and those failing with why and since when', async () => {
        await setUp();
        api.keepAlive.mockResolvedValue(
            view({
                folders: [
                    folder({
                        error: 'The network name cannot be found.',
                        failingSince: '2026-10-22T09:00:00Z',
                        durationMilliseconds: null,
                    }),
                ],
            }),
        );
        await open('/admin?section=keepAlive&page=status');

        expect(element.querySelector('.settings-status')!.getAttribute('data-state')).toBe('unavailable');
        expect(text()).toContain('1 folder not answering');
        expect(element.querySelector('.keep-alive-row')!.classList).toContain('failed');
        expect(element.querySelector('.keep-alive-error')!.textContent).toContain('The network name cannot be found.');
        expect(element.querySelector('.keep-alive-error')!.textContent).toContain('Failing since');

        TestBed.resetTestingModule();
        await setUp();
        api.keepAlive.mockResolvedValue(view({ folders: [folder()] }));
        await open('/admin?section=keepAlive');
        expect(element.querySelector('.settings-status')!.getAttribute('data-state')).toBe('idle');
        expect(text()).toContain('On for folders on a network share, every 240 seconds.');
    });

    it('lists more folders after the library folder, and says when a file was written', async () => {
        await setUp();
        api.keepAlive.mockResolvedValue(
            view({
                method: 'touch',
                folders: [folder({ method: 'touch' }), folder({ path: 'NAS/Photos', isRoot: false })],
            }),
        );
        await open('/admin?section=keepAlive');

        expect([...element.querySelectorAll('.keep-alive-name')].map((n) => n.textContent)).toEqual([
            'Library folder',
            'NAS/Photos',
        ]);
        const details = [...element.querySelectorAll('.keep-alive-detail')].map((d) => d.textContent!);
        expect(details[0]).toContain('file written');
        expect(details[1]).not.toContain('file written');
    });

    it('opens its settings from the status', async () => {
        await setUp();
        api.keepAlive.mockResolvedValue(view());
        await open('/admin?section=keepAlive');

        buttonNamed(element, 'Settings')!.click();
        await settle();

        expect(url()).toBe('/admin?section=keepAlive&page=settings');
        expect(element.textContent).toContain('Keep the library folder alive');
    });

    it('is only for those with its right', () => {
        const pages = (rights: string[]) =>
            visibleSections((wanted) => wanted.some((r) => rights.includes(r)))
                .find((s) => s.id === 'keepAlive')
                ?.subpages.map((p) => p.id) ?? [];
        expect(pages([Rights.keepAliveSettings])).toEqual(['status', 'settings']);
        expect(pages([Rights.serverSettings])).toEqual(['settings']);
        expect(pages([Rights.scanningSettings])).toEqual([]);
    });
});
