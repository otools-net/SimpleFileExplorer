import { TestBed } from '@angular/core/testing';
import { Rights } from '../core/rights';
import { SearchResults } from '../library/library.models';
import { ApiMock, fakeConfig, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { healthCheckParams, healthChecks } from './health-checks';
import { HealthPageComponent } from './health-page.component';

function results(total: number, capped = false): SearchResults {
    return { query: '', path: '', items: [], limit: 1, hasMore: false, next: null, total, totalCapped: capped };
}

describe('library health page', () => {
    let api: ApiMock;

    async function render(): Promise<HTMLElement> {
        const fixture = TestBed.createComponent(HealthPageComponent);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    const counts = (element: HTMLElement) =>
        Object.fromEntries(
            [...element.querySelectorAll<HTMLElement>('.health-check')].map((check) => [
                check.dataset['check'],
                check.querySelector('.health-count')?.textContent?.trim(),
            ]),
        );

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    afterEach(() => {
        vi.restoreAllMocks();
        TestBed.resetTestingModule();
    });

    it('counts each search in the whole library, one after the other, the cap shown with a plus', async () => {
        await loadConfig(api, fakeConfig());
        let running = 0;
        let most = 0;
        api.search.mockImplementation(async (ask: { q: string }) => {
            most = Math.max(most, ++running);
            await Promise.resolve();
            running--;
            if (ask.q === 'health:temp') return results(12);
            if (ask.q === 's:>=1gb') return results(10_000, true);
            if (ask.q === 'health:name') throw new Error('down');
            return results(0);
        });

        const element = await render();

        expect(counts(element)).toEqual({
            temp: '12',
            empty: '0',
            broken: '0',
            badext: '0',
            name: 'Not counted',
            big: '10,000+',
        });
        expect(most).toBe(1);
        expect(api.search).toHaveBeenCalledWith(
            expect.objectContaining({ q: 'health:temp', path: '', limit: 1, after: null }),
        );
    });

    it('opens each search in the listing, the biggest files by size from the biggest', () => {
        const params = Object.fromEntries(healthChecks().map((check) => [check.id, healthCheckParams(check)]));

        expect(params['temp']).toEqual(expect.objectContaining({ q: 'health:temp', path: null, sort: null }));
        expect(params['big']).toEqual(expect.objectContaining({ q: 's:>=1gb', sort: 'size', desc: '1' }));
    });

    it('links to the duplicates only for accounts that see them', async () => {
        await loadConfig(api, limitedConfig([Rights.browse]));
        api.search.mockResolvedValue(results(0));

        const element = await render();

        expect(element.querySelectorAll('.health-check')).toHaveLength(6);
        expect(element.querySelector('a[href*="duplicates"]')).toBeNull();
    });

    it('counts nothing for an account that may not search', async () => {
        await loadConfig(api, limitedConfig([]));

        const element = await render();

        expect(element.querySelector('.health-check')).toBeNull();
        expect(element.textContent).toContain("You can't search this space");
        expect(api.search).not.toHaveBeenCalled();
    });
});
