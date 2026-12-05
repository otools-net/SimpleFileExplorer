import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Rights } from '../../core/rights';
import { ALL_RIGHTS, ApiMock, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ListingStore } from '../listing.store';
import { FavouritesLinkComponent } from './favourites-link.component';

@Component({
    selector: 'sfe-favourites-host',
    imports: [FavouritesLinkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `<aside class="sidebar"><section sfeFavouritesLink></section></aside>`,
})
class HostComponent {}

describe('Favourites in the sidebar', () => {
    let api: ApiMock;

    async function render(rights: string[]): Promise<HTMLElement> {
        await loadConfig(api, limitedConfig(rights));
        const fixture = TestBed.createComponent(HostComponent);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement;
    }

    beforeEach(() => {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    it('searches the favourites across the library, marked current while shown', async () => {
        const element = await render(ALL_RIGHTS);
        const link = element.querySelector<HTMLAnchorElement>('.quick-link-target')!;

        expect(element.querySelector<HTMLElement>('section.favourites-link')!.hidden).toBe(false);
        expect(link.textContent).toContain('My favourites');
        expect(decodeURIComponent(link.getAttribute('href')!)).toContain('q=fav:yes');
        expect(link.getAttribute('href')).not.toContain('path=');

        TestBed.inject(ListingStore).route.set({ path: '', q: 'fav:yes', sort: '', desc: false });
        await settle();
        TestBed.tick();
        expect(link.getAttribute('aria-current')).toBe('page');
    });

    it('is hidden from accounts that keep no favourites', async () => {
        const element = await render(ALL_RIGHTS.filter((right) => right !== Rights.favourites));

        expect(element.querySelector<HTMLElement>('section.favourites-link')!.hidden).toBe(true);
    });
});
