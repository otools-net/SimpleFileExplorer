import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { Dialogs } from '../dialogs.service';
import { ListingStore } from '../listing.store';
import { SearchBoxState } from '../search-explain/search-box-state';
import { SearchFiltersDialog } from './search-filters.dialog';
import { SearchFacets } from './search-filters.models';

describe('SearchFiltersDialog', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<SearchFiltersDialog>;
    let element: HTMLElement;
    let navigate: ReturnType<typeof vi.spyOn>;
    let box: SearchBoxState;

    const field = (name: string) => element.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
    const submit = () => element.querySelector<HTMLButtonElement>('button[type=submit]')!;
    const button = (text: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent!.trim() === text)!;

    async function open(query: string): Promise<void> {
        box.text.set(query);
        TestBed.inject(Dialogs).searchFilters()!.open();
        await settle();
    }

    async function type(name: string, value: string): Promise<void> {
        field(name).value = value;
        field(name).dispatchEvent(new Event('input'));
        await settle();
    }

    beforeEach(async () => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        navigate = vi.spyOn(TestBed.inject(ListingStore), 'navigate').mockImplementation(() => {});
        box = TestBed.inject(SearchBoxState);
        fixture = TestBed.createComponent(SearchFiltersDialog);
        element = fixture.nativeElement;
        await fixture.whenStable();
    });

    afterEach(() => vi.restoreAllMocks());

    it('reads the search of the box into its fields', async () => {
        await open('holiday type:video s:>=10mb t:"Home made"');

        expect(field('type-video').checked).toBe(true);
        expect(field('type-image').checked).toBe(false);
        expect(field('size-min').value).toBe('10mb');
        expect(element.querySelector('.search-filters-tags')!.textContent).toContain('Home made');
    });

    it('writes the fields into the search, keeping the other terms, and searches', async () => {
        await open('holiday -e:mkv');

        field('type-image').click();
        await type('taken-from', '2024');
        await type('artist', 'Nina Simone');
        submit().click();

        const q = 'holiday -e:mkv type:image taken:>=2024 artist:"Nina Simone"';
        expect(navigate).toHaveBeenCalledWith({ q });
        expect(box.text()).toBe(q);
    });

    it('says which value it cannot read', async () => {
        await open('');

        await type('size-min', 'big');

        expect(element.querySelector('.field-error')!.textContent).toContain("can't read this size");
    });

    it('keeps its fields off for a search with alternatives', async () => {
        await open('cat, dog');

        expect(element.querySelector('.search-filters-note')).not.toBeNull();
        expect(submit().disabled).toBe(true);
    });

    it('counts the files of the search, and keeps only those of a count picked', async () => {
        const facets: SearchFacets = {
            total: 12,
            tooMany: false,
            timedOut: false,
            kinds: [{ value: 'image', term: 'type:image', count: 9 }],
            extensions: [{ value: 'jpg', term: 'e:jpg', count: 9 }],
            years: [{ value: '2024', term: 'taken:2024', count: 4 }],
            tags: [],
        };
        api.searchFacets.mockResolvedValue(facets);
        await open('holiday');

        button('Show counts').click();
        await settle();

        expect(api.searchFacets).toHaveBeenCalledWith({ q: 'holiday', path: '' });
        expect(element.querySelector('.search-filters-count-summary')!.textContent).toContain('12 files');
        const counts = [...element.querySelectorAll<HTMLButtonElement>('.search-filters-count')];
        expect(counts.map((c) => [...c.querySelectorAll('span')].map((span) => span.textContent).join(' '))).toEqual([
            'Photos 9',
            'jpg 9',
            '2024 4',
        ]);

        counts[2].click();
        await settle();

        expect(navigate).toHaveBeenCalledWith({ q: 'holiday taken:2024' });
        expect(api.searchFacets).toHaveBeenLastCalledWith({ q: 'holiday taken:2024', path: '' });
    });

    it('says when there are too many files to count', async () => {
        api.searchFacets.mockResolvedValue({
            total: 10_001,
            tooMany: true,
            timedOut: false,
            kinds: [],
            extensions: [],
            years: [],
            tags: [],
        });
        await open('');

        button('Show counts').click();
        await settle();

        expect(element.querySelector('.search-filters-count-summary')!.textContent).toContain('more than');
    });
});
