import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, fakeConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { Rights } from '../../core/rights';
import type { ExposureReport } from '../admin.models';
import { ExposureCheckComponent } from './exposure-check.component';
import { exposureLines } from './exposure-texts';

describe('Exposure check', () => {
    @Component({ imports: [ExposureCheckComponent], template: `<sfe-exposure-check />` })
    class Host {}

    let api: ApiMock;
    let fixture: ComponentFixture<Host>;
    const element = () => fixture.nativeElement as HTMLElement;
    const text = () => element().textContent!.replace(/\s+/g, ' ').trim();

    const REPORT: ExposureReport = {
        items: [
            { id: 'links-followed', level: 'notice', setting: 'Sfe:Security:LinksOutsideLibrary' },
            { id: 'unannounced-proxy', level: 'warning', detail: 'https://myserver' },
        ],
    };

    async function create(report: ExposureReport, config = fakeConfig({ mode: 'external' })): Promise<void> {
        api.exposure.mockResolvedValue(report);
        await loadConfig(api, config);
        fixture = TestBed.createComponent(Host);
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    afterEach(() => TestBed.resetTestingModule());

    it('lists what was found, warnings first, with the setting that changes each and the help', async () => {
        await create(REPORT);

        const items = [...element().querySelectorAll('li')];
        expect(items.map((item) => item.classList.contains('warning'))).toEqual([true, false]);
        expect(items[0].textContent).toContain('https://myserver');
        expect(items[1].querySelector('code')!.textContent).toBe('Sfe:Security:LinksOutsideLibrary');
        expect(element().querySelector('.exposure-check-help')!.getAttribute('href')).toBe(
            'help?page=administration%2Finternet.md',
        );
    });

    it('leads from "https not required" to the installation page, where it is turned on', async () => {
        await create({ items: [{ id: 'https-not-required', level: 'warning', setting: 'Sfe:Security:RequireHttps' }] });

        const link = element().querySelector<HTMLAnchorElement>('li a')!;
        expect(link.textContent).toBe('Use https only…');
        expect(link.getAttribute('href')).toBe('/admin?section=system&page=installation');
    });

    it('tells that the name is announced on the local network, and where it is turned off', async () => {
        const announced = {
            id: 'local-name',
            level: 'notice',
            detail: 'photos.local',
            setting: 'Sfe:LocalName:Enabled',
        };
        await create({ items: [announced] as ExposureReport['items'] });

        expect(text()).toContain('SFE announces itself on your local network as photos.local');
        const link = element().querySelector<HTMLAnchorElement>('li a')!;
        expect(link.textContent).toBe('Name on the network…');
        expect(link.getAttribute('href')).toBe('/admin?section=system&page=installation');
    });

    it('names the spaces open as a network drive, and leads to https when WebDAV goes over plain http', async () => {
        const items = [
            { id: 'webdav-on', level: 'notice', detail: 'Family, Work', setting: 'Sfe:WebDav:Enabled' },
            { id: 'webdav-without-https', level: 'warning', setting: 'Sfe:Security:RequireHttps' },
        ];
        await create({ items } as ExposureReport);

        const lines = [...element().querySelectorAll('li')];
        expect(lines[0].textContent).toContain('a network drive sends its access token in clear');
        expect(lines[0].querySelector('a')!.textContent).toBe('Use https only…');
        expect(lines[1].textContent).toContain('with an access token: Family, Work.');
    });

    it('names the spaces with public links, and leads to https when links go over plain http', async () => {
        const items = [
            { id: 'shares-on', level: 'notice', detail: 'Family', setting: 'Sfe:Shares:Enabled' },
            { id: 'shares-without-https', level: 'warning', setting: 'Sfe:Security:RequireHttps' },
        ];
        await create({ items } as ExposureReport);

        const lines = [...element().querySelectorAll('li')];
        expect(lines[0].textContent).toContain('its password and the shared files cross the network in clear');
        expect(lines[0].querySelector('a')!.getAttribute('href')).toBe('/admin?section=system&page=installation');
        expect(lines[1].textContent).toContain('people without an account can open: Family.');
        const settings = lines[1].querySelector('a')!;
        expect(settings.textContent).toBe('Public link settings…');
        expect(settings.getAttribute('href')).toBe('/admin?section=access&page=shareSettings');
    });

    it('tells that the metrics page answers whoever sends its token', async () => {
        const items = [{ id: 'metrics-token', level: 'notice', setting: 'Sfe:Metrics:Token' }];
        await create({ items } as ExposureReport);

        expect(text()).toContain('The metrics page for Prometheus answers anyone who sends its token');
        expect(text()).toContain('Sfe:Metrics:Token');
    });

    it('says nothing was found on an External server set up well', async () => {
        await create({ items: [] });

        expect(text()).toContain('Nothing found');
    });

    it('stays out of the way of a Local server with nothing found', async () => {
        await create({ items: [] }, fakeConfig({ mode: 'local' }));

        expect(element().querySelector('.exposure-check')).toBeNull();
    });

    it('is not asked for without the right to the server settings', async () => {
        await create(REPORT, fakeConfig({ rights: [Rights.browse] }));

        expect(api.exposure).not.toHaveBeenCalled();
        expect(element().querySelector('.exposure-check')).toBeNull();
    });

    it('leaves out an item this client does not know', () => {
        expect(exposureLines([{ id: 'from-a-newer-server', level: 'warning' }])).toEqual([]);
    });
});
