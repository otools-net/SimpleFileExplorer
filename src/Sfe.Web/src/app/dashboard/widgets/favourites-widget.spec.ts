import { TestBed } from '@angular/core/testing';
import { ListingStore } from '../../library/listing.store';
import { SearchResults } from '../../library/library.models';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { FavouritesWidgetComponent } from './favourites-widget.component';

function results(items = [item('Media/photo.jpg'), item('Docs/notes.txt')], total = 2): SearchResults {
    return { query: 'fav:yes', path: '', items, limit: 10, hasMore: false, next: null, total, totalCapped: false };
}

describe('Favourites widget', () => {
    let api: ApiMock;

    async function render(): Promise<HTMLElement> {
        await loadConfig(api);
        const fixture = TestBed.createComponent(FavouritesWidgetComponent);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement;
    }

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    afterEach(() => vi.restoreAllMocks());

    it('lists the first favourites, each opening in its folder, and links to all of them', async () => {
        api.search.mockResolvedValue(results(undefined, 23));
        const reveal = vi.spyOn(TestBed.inject(ListingStore), 'reveal').mockResolvedValue(undefined as never);

        const element = await render();
        element.querySelector<HTMLAnchorElement>('[data-favourite="Media/photo.jpg"] a')!.click();

        expect(api.search).toHaveBeenCalledWith(expect.objectContaining({ q: 'fav:yes', path: '', limit: 10 }));
        expect([...element.querySelectorAll('.quick-link-name')].map((name) => name.textContent)).toEqual([
            'photo.jpg',
            'notes.txt',
        ]);
        expect(reveal).toHaveBeenCalledWith('Media/photo.jpg', null, true);
        const all = element.querySelector<HTMLAnchorElement>('.dashboard-favourites-all')!;
        expect(all.textContent?.trim()).toBe('See all 23 in the library');
        expect(all.getAttribute('href')).toContain('q=fav:yes');
    });

    it('says how to add favourites when there are none, and when they could not be read', async () => {
        api.search.mockResolvedValue(results([], 0));
        expect((await render()).textContent).toContain('No favourites yet.');

        TestBed.resetTestingModule();
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        api.search.mockRejectedValue(new Error('Offline'));
        expect((await render()).textContent).toContain('Your favourites could not be read.');
    });
});
