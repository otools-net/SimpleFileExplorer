import { TestBed } from '@angular/core/testing';
import { ApiMock, mockApi, settle, testProviders } from '../../../testing/fakes';
import { BrandingView } from './branding.models';
import { Branding, pictureLink } from './branding.service';

describe('Branding', () => {
    const VIEW: BrandingView = {
        name: 'Family photos',
        accent: null,
        logo: 'api/v1/branding/logo?v=8de0c4a1-3f2',
        background: null,
    };
    let api: ApiMock;

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    afterEach(() => {
        TestBed.resetTestingModule();
        localStorage.removeItem('sfe.branding');
        document.querySelectorAll('link[data-test]').forEach((link) => link.remove());
    });

    it("shows SFE's own until the server names another, then keeps it for the next page load", async () => {
        api.branding.mockResolvedValue(VIEW);
        const branding = TestBed.inject(Branding);
        expect(branding.shownName()).toBe('SFE');

        await branding.load();
        await branding.load();

        expect(api.branding).toHaveBeenCalledTimes(1);
        expect([branding.shownName(), branding.logo()]).toEqual(['Family photos', VIEW.logo]);
        expect(JSON.parse(localStorage.getItem('sfe.branding')!)).toEqual(VIEW);
    });

    it('starts from the branding seen last, and keeps it when the server is not reachable', async () => {
        localStorage.setItem('sfe.branding', JSON.stringify(VIEW));
        api.branding.mockRejectedValue(new Error('offline'));
        const branding = TestBed.inject(Branding);

        await branding.load();

        expect(branding.shownName()).toBe('Family photos');
    });

    it('uses only picture links that the server makes', () => {
        expect(pictureLink('api/v1/branding/background?v=1a-2b')).toBe('api/v1/branding/background?v=1a-2b');
        for (const link of ['https://example/logo.png', 'api/v1/branding/logo', 'api/v1/branding/logo?v=1")', null])
            expect(pictureLink(link)).toBeNull();
    });

    it('loads the style sheet of the colour again after a change, replacing the old one once loaded', async () => {
        const old = document.createElement('link');
        old.rel = 'stylesheet';
        old.dataset['test'] = '';
        old.setAttribute('href', 'branding.css');
        document.head.append(old);
        api.branding.mockResolvedValue(VIEW);

        await TestBed.inject(Branding).refresh();
        await settle();
        const links = [...document.querySelectorAll<HTMLLinkElement>('link[data-test]')];

        // jsdom tells the new sheet loaded at once: the old one is gone, the new one under a new address.
        expect(links.map((link) => link.getAttribute('href'))).toEqual([
            expect.stringMatching(/^branding\.css\?v=\d+$/),
        ]);
        expect(document.contains(old)).toBe(false);
    });
});
