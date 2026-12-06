import { TestBed } from '@angular/core/testing';
import { ListingStore } from '../../library/listing.store';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { CONTINUE_SHOWN, ContinueWidgetComponent } from './continue-widget.component';

describe('the dashboard card Continue', () => {
    let api: ApiMock;

    async function render(): Promise<HTMLElement> {
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
        const fixture = TestBed.createComponent(ContinueWidgetComponent);
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    beforeEach(() => {
        api = mockApi();
    });

    it('lists what the account started, with where it stopped, and opens it in its folder', async () => {
        api.continueList.mockResolvedValue({
            items: [
                item('Books/Guide.pdf', { kind: 'file', playback: { position: 12, duration: 300, finished: false } }),
                item('Books/Novel.epub', {
                    kind: 'file',
                    playback: { position: 37.4, duration: 100, finished: false, place: 'epubcfi(/6/4!/4)' },
                }),
                item('Media/Film.mkv', {
                    duration: 2700,
                    playback: { position: 760, duration: 2700, finished: false },
                }),
            ],
        });
        const element = await render();

        expect(api.continueList).toHaveBeenCalledWith(CONTINUE_SHOWN);
        const rows = [...element.querySelectorAll<HTMLElement>('[data-continue]')];
        expect(rows.map((row) => row.dataset['continue'])).toEqual([
            'Books/Guide.pdf',
            'Books/Novel.epub',
            'Media/Film.mkv',
        ]);
        expect(rows.map((row) => row.querySelector('.dashboard-card-note')!.textContent)).toEqual([
            'Page 12 of 300',
            '37 % read',
            '12:40 of 45:00',
        ]);
        expect(rows[0].querySelector<HTMLElement>('.continue-bar > span')!.style.width).toBe('4%');

        const reveal = vi.spyOn(TestBed.inject(ListingStore), 'reveal').mockImplementation(() => undefined);
        rows[2].querySelector<HTMLElement>('a')!.click();
        expect(reveal).toHaveBeenCalledWith('Media/Film.mkv', null, true);
    });

    it('says when there is nothing to continue', async () => {
        api.continueList.mockResolvedValue({ items: [] });
        const element = await render();

        expect(element.textContent).toContain('Nothing to continue.');
    });
});
