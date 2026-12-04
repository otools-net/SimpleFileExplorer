import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { QuickLink, SearchResults } from '../../library/library.models';
import { COUNT_TTL_MS } from '../../library/quick-links/search-counts';
import { ApiMock, fakeConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { PlacesWidgetComponent } from './places-widget.component';
import { SavedSearchesWidgetComponent } from './saved-searches-widget.component';

const PHOTOS: QuickLink = { id: 1, path: 'Photos', name: 'Photos', kind: 'directory', extension: null, exists: true };

function search(id: number, query: string, overrides: Partial<QuickLink> = {}): QuickLink {
    return {
        id,
        path: 'Photos',
        name: `Search ${id}`,
        kind: 'directory',
        extension: null,
        exists: true,
        query,
        ...overrides,
    };
}

function results(total: number | null, capped = false, items = 1): SearchResults {
    const item = {
        name: 'a.jpg',
        path: 'Photos/a.jpg',
        kind: 'image' as const,
        extension: 'jpg',
        size: 1,
        modified: null,
    };
    return {
        query: '',
        path: '',
        items: Array(items).fill(item),
        limit: 1,
        hasMore: true,
        next: 'x',
        total,
        totalCapped: capped,
    };
}

describe('saved searches widget', () => {
    let api: ApiMock;

    async function render(component: Type<unknown>): Promise<HTMLElement> {
        const fixture = TestBed.createComponent(component);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    const counts = (element: HTMLElement) =>
        [...element.querySelectorAll('.saved-search-count')].map((count) => count.textContent);

    beforeEach(async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig());
    });

    afterEach(() => {
        vi.useRealTimers();
        vi.restoreAllMocks();
        TestBed.resetTestingModule();
    });

    it('lists the saved searches with how many files each finds, the cap shown with a plus', async () => {
        api.quickLinks.mockResolvedValue([PHOTOS, search(2, 'e:jpg'), search(3, 'cat')]);
        api.search.mockImplementation(async (ask: { q: string }) =>
            ask.q === 'cat' ? results(10_000, true) : results(1234),
        );

        const element = await render(SavedSearchesWidgetComponent);

        expect([...element.querySelectorAll('.quick-link-name')].map((name) => name.textContent)).toEqual([
            'Search 2',
            'Search 3',
        ]);
        expect(counts(element)).toEqual([(1234).toLocaleString(), `${(10_000).toLocaleString()}+`]);
        expect(api.search).toHaveBeenCalledWith({
            q: 'e:jpg',
            path: 'Photos',
            after: null,
            limit: 1,
            sort: 'path',
            desc: false,
        });
        const href = element.querySelector('[data-saved-search="3"] a')!.getAttribute('href')!;
        expect(href).toContain('q=cat');
    });

    it('counts a search once a minute at most, and never one whose folder is gone', async () => {
        vi.useFakeTimers({ toFake: ['Date'] });
        api.quickLinks.mockResolvedValue([search(2, 'e:jpg'), search(3, 'cat', { exists: false })]);
        api.search.mockResolvedValue(results(5));

        await render(SavedSearchesWidgetComponent);
        await render(SavedSearchesWidgetComponent);
        expect(api.search).toHaveBeenCalledTimes(1);

        vi.setSystemTime(Date.now() + COUNT_TTL_MS + 1);
        await render(SavedSearchesWidgetComponent);
        expect(api.search).toHaveBeenCalledTimes(2);
    });

    it('says how to save a search while there are none', async () => {
        api.quickLinks.mockResolvedValue([PHOTOS]);
        const element = await render(SavedSearchesWidgetComponent);
        expect(element.textContent).toContain('No saved searches yet');
        expect(api.search).not.toHaveBeenCalled();
    });

    it('opens a saved search from the Home and quick links card too', async () => {
        api.homeFolder.mockResolvedValue({
            path: null,
            name: null,
            exists: false,
            chosen: false,
            group: null,
            groupPath: null,
        });
        api.quickLinks.mockResolvedValue([search(2, 'e:jpg', { order: { field: 'size', descending: false } })]);
        const element = await render(PlacesWidgetComponent);

        const href = element.querySelector('[data-quick-link="/2"] a')!.getAttribute('href')!;
        expect(href).toContain('q=e:jpg');
        expect(href).toContain('sort=size');
        expect(api.search).not.toHaveBeenCalled();
    });
});
