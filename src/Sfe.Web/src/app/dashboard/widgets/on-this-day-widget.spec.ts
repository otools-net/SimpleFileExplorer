import { TestBed } from '@angular/core/testing';
import { ListingStore } from '../../library/listing.store';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { localDate, ON_THIS_DAY_SHOWN, OnThisDayWidgetComponent } from './on-this-day-widget.component';

describe('On this day widget', () => {
    let api: ApiMock;

    async function render(): Promise<HTMLElement> {
        await loadConfig(api);
        const fixture = TestBed.createComponent(OnThisDayWidgetComponent);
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

    it('asks for today on this device and groups the pictures by year, each opening in its folder', async () => {
        const pictures = Array.from({ length: 8 }, (_, i) => item(`Photos/2024/${i}.jpg`));
        api.onThisDay.mockResolvedValue({
            month: 12,
            day: 6,
            years: [
                { year: 2024, count: 31, items: pictures },
                { year: 2019, count: 1, items: [item('Photos/2019/sea.jpg')] },
            ],
        });
        const reveal = vi.spyOn(TestBed.inject(ListingStore), 'reveal').mockResolvedValue(undefined as never);

        const element = await render();
        element.querySelector<HTMLAnchorElement>('[data-year="2019"] .on-this-day-pictures a')!.click();

        expect(api.onThisDay).toHaveBeenCalledWith(localDate(new Date()));
        const years = [...element.querySelectorAll<HTMLElement>('.on-this-day-year')];
        expect(years.map((year) => year.dataset['year'])).toEqual(['2024', '2019']);
        expect(years[0].querySelectorAll('img')).toHaveLength(ON_THIS_DAY_SHOWN);
        const count = years[0].querySelector<HTMLAnchorElement>('.on-this-day-heading a')!;
        expect(count.textContent?.trim()).toBe('31 pictures and videos');
        expect(decodeURIComponent(count.getAttribute('href')!)).toContain(
            `q=taken:2024${localDate(new Date()).slice(4)}`,
        );
        expect(reveal).toHaveBeenCalledWith('Photos/2019/sea.jpg', null, true);
    });

    it('says when nothing was taken on this day, and when it could not be read', async () => {
        api.onThisDay.mockResolvedValue({ month: 12, day: 6, years: [] });
        expect((await render()).textContent).toContain('No pictures or videos were taken on this day');

        TestBed.resetTestingModule();
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        api.onThisDay.mockRejectedValue(new Error('Offline'));
        expect((await render()).textContent).toContain('could not be read');
    });

    it('writes the day on the device clock', () => {
        expect(localDate(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
    });
});
