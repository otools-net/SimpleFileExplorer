import { ComponentFixture, TestBed } from '@angular/core/testing';
import { fakeConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { DetailsPanel } from '../details/details-panel.service';
import { ListingStore } from '../listing.store';
import { Popovers } from './popovers.service';
import { ViewMenuComponent } from './view-menu.component';

describe('ViewMenuComponent', () => {
    let fixture: ComponentFixture<ViewMenuComponent>;
    let element: HTMLElement;
    let store: ListingStore;

    const button = () => element.querySelector<HTMLButtonElement>('.view-button')!;
    const panel = () => element.querySelector<HTMLElement>('#view-panel')!;
    const layout = (view: string) => element.querySelector<HTMLButtonElement>(`.view-layout[data-view="${view}"]`)!;

    beforeEach(async () => {
        localStorage.clear();
        const api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api, fakeConfig());
        store = TestBed.inject(ListingStore);
        vi.spyOn(store, 'navigate').mockImplementation(() => {});
        fixture = TestBed.createComponent(ViewMenuComponent);
        element = fixture.nativeElement;
        await settle();
    });

    afterEach(() => vi.restoreAllMocks());

    it('opens its panel from the button, and closes it with Escape, giving the focus back', async () => {
        expect(panel().hidden).toBe(true);
        button().click();
        await settle();
        expect(panel().hidden).toBe(false);
        expect(button().getAttribute('aria-expanded')).toBe('true');

        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
        await settle();
        expect(panel().hidden).toBe(true);
        expect(document.activeElement).toBe(button());
    });

    it('chooses the layout, which the button then shows, and keeps the panel open', async () => {
        TestBed.inject(Popovers).toggle('view');
        await settle();
        expect(layout('grid').getAttribute('aria-pressed')).toBe('true');

        layout('list').click();
        await settle();
        expect(store.view()).toBe('list');
        expect(layout('list').getAttribute('aria-pressed')).toBe('true');
        expect(layout('grid').getAttribute('aria-pressed')).toBe('false');
        expect(button().querySelector('use')?.getAttribute('href') ?? button().innerHTML).toContain('list');
        expect(panel().hidden).toBe(false);
    });

    it('offers the tile size in the grid only', async () => {
        expect(element.querySelector('sfe-tile-size')).not.toBeNull();
        store.setView('list');
        await settle();
        expect(element.querySelector('sfe-tile-size')).toBeNull();
    });

    it('switches the details panel where the screen has room for it', async () => {
        const details = TestBed.inject(DetailsPanel);
        details.narrowScreen.set(false);
        await settle();
        const toggle = element.querySelector<HTMLInputElement>('input.details-toggle')!;
        expect(toggle.checked).toBe(details.open());
        toggle.click();
        await settle();
        expect(details.open()).toBe(true);

        details.narrowScreen.set(true);
        await settle();
        expect(element.querySelector('input.details-toggle')).toBeNull();
    });
});
