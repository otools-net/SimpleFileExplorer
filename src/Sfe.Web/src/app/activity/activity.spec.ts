import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, ParamMap } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { ActivityLine } from '../core/models/activity.models';
import { Rights } from '../core/rights';
import { RecentlyAddedWidgetComponent } from '../dashboard/widgets/recently-added-widget.component';
import { ListingStore } from '../library/listing.store';
import { ApiMock, fakeConfig, limitedConfig, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { ActivityPageComponent } from './activity-page.component';
import { lineText } from './activity-texts';

function line(overrides: Partial<ActivityLine> = {}): ActivityLine {
    return {
        id: 1,
        kind: 'added',
        path: 'Photos/2026',
        from: null,
        actor: 'account',
        name: 'Ana',
        mine: false,
        count: 1,
        folders: false,
        names: ['beach.jpg'],
        detail: null,
        at: '2026-12-07T10:00:00Z',
        ...overrides,
    };
}

describe('the activity', () => {
    describe('sentences', () => {
        it('tells one item by its name and several by their number, files or folders', () => {
            expect(lineText(line())).toBe('Ana added beach.jpg to Photos/2026.');
            expect(lineText(line({ count: 120, names: ['a.jpg', 'b.jpg'] }))).toBe(
                'Ana added 120 files to Photos/2026.',
            );
            expect(lineText(line({ count: 2, folders: true, names: ['Day 1', 'Day 2'], path: '' }))).toBe(
                'Ana added 2 folders to the top of the library.',
            );
            expect(lineText(line({ folders: true, names: ['Day 1'] }))).toBe(
                'Ana added the folder Day 1 to Photos/2026.',
            );
        });

        it('names who did it: you, an account, someone without one, a scan', () => {
            expect(lineText(line({ mine: true, kind: 'deleted', count: 3 }))).toBe(
                'You deleted 3 files from Photos/2026.',
            );
            expect(lineText(line({ name: null, kind: 'deleted' }))).toBe('Someone deleted beach.jpg from Photos/2026.');
            expect(lineText(line({ actor: 'visitor', name: null }))).toBe(
                'Someone without an account added beach.jpg to Photos/2026.',
            );
            expect(lineText(line({ actor: 'none', name: null, count: 12 }))).toBe(
                'A scan found 12 new files in Photos/2026.',
            );
            expect(lineText(line({ actor: 'none', name: null }))).toBe(
                'A scan found the new file beach.jpg in Photos/2026.',
            );
        });

        it('tells moves, copies, renames, restores and tags', () => {
            expect(lineText(line({ kind: 'moved', from: 'Inbox', count: 4 }))).toBe(
                'Ana moved 4 files from Inbox to Photos/2026.',
            );
            expect(lineText(line({ kind: 'moved' }))).toBe('Ana moved beach.jpg to Photos/2026.');
            expect(lineText(line({ kind: 'copied', from: '' }))).toBe(
                'Ana copied beach.jpg from the top of the library to Photos/2026.',
            );
            expect(lineText(line({ kind: 'renamed', detail: 'IMG_1.jpg' }))).toBe(
                'Ana renamed IMG_1.jpg to beach.jpg in Photos/2026.',
            );
            expect(lineText(line({ kind: 'renamed', detail: 'IMG_1.jpg', count: 30 }))).toBe(
                'Ana renamed 30 files in Photos/2026.',
            );
            expect(lineText(line({ kind: 'restored' }))).toBe('Ana restored beach.jpg from the trash to Photos/2026.');
            expect(lineText(line({ kind: 'tagged', detail: 'Holidays', count: 8 }))).toBe(
                'Ana gave the tag Holidays to 8 files in Photos/2026.',
            );
        });
    });

    describe('page', () => {
        let api: ApiMock;
        let query: BehaviorSubject<ParamMap>;

        async function render(): Promise<HTMLElement> {
            const fixture = TestBed.createComponent(ActivityPageComponent);
            fixture.detectChanges();
            await settle();
            fixture.detectChanges();
            return fixture.nativeElement as HTMLElement;
        }

        beforeEach(() => {
            api = mockApi();
            query = new BehaviorSubject(convertToParamMap({ path: 'Photos' }));
            TestBed.configureTestingModule({
                providers: [...testProviders(api), { provide: ActivatedRoute, useValue: { queryParamMap: query } }],
            });
        });

        afterEach(() => {
            vi.restoreAllMocks();
            TestBed.resetTestingModule();
        });

        it("reads a folder's activity, links its folders and files, and reads more by key", async () => {
            await loadConfig(api, fakeConfig());
            api.activity
                .mockResolvedValueOnce({ items: [line({ id: 2 })], next: 'cursor-2' })
                .mockResolvedValueOnce({ items: [line({ id: 1, kind: 'deleted', names: ['old.jpg'] })], next: null });
            const reveal = vi.spyOn(TestBed.inject(ListingStore), 'reveal').mockImplementation(() => undefined);

            const element = await render();
            expect(api.activity).toHaveBeenCalledWith(
                { path: 'Photos', kinds: '', before: null, limit: 50 },
                expect.any(AbortSignal),
            );
            expect(element.querySelector('.activity-scope')!.textContent).toContain('Photos');
            element.querySelector<HTMLElement>('.activity-item')!.click();
            expect(reveal).toHaveBeenCalledWith('Photos/2026/beach.jpg', null, true);

            element.querySelector<HTMLButtonElement>('.activity-more-button')!.click();
            await settle();
            expect(api.activity).toHaveBeenLastCalledWith(
                { path: 'Photos', kinds: '', before: 'cursor-2', limit: 50 },
                expect.any(AbortSignal),
            );
        });

        it('says when nothing happened, and when the account may not see the activity', async () => {
            await loadConfig(api, fakeConfig());
            api.activity.mockResolvedValue({ items: [], next: null });
            const empty = await render();
            expect(empty.textContent).toContain('Nothing has happened here yet');
            TestBed.resetTestingModule();

            api = mockApi();
            TestBed.configureTestingModule({
                providers: [...testProviders(api), { provide: ActivatedRoute, useValue: { queryParamMap: query } }],
            });
            await loadConfig(api, limitedConfig([Rights.browse]));
            const refused = await render();
            expect(refused.textContent).toContain("You can't see the activity");
            expect(api.activity).not.toHaveBeenCalled();
        });
    });

    describe('dashboard card', () => {
        let api: ApiMock;

        beforeEach(() => {
            api = mockApi();
            TestBed.configureTestingModule({ providers: testProviders(api) });
        });

        afterEach(() => TestBed.resetTestingModule());

        it('lists what was added and copied, grouped, without the names', async () => {
            await loadConfig(api, fakeConfig());
            api.activity.mockResolvedValue({ items: [line({ count: 120, names: ['a.jpg'] })], next: null });
            const fixture = TestBed.createComponent(RecentlyAddedWidgetComponent);
            fixture.detectChanges();
            await settle();
            fixture.detectChanges();
            const element = fixture.nativeElement as HTMLElement;

            expect(api.activity).toHaveBeenCalledWith({ kinds: 'added,copied', limit: 6 });
            expect(element.querySelector('.activity-text')!.textContent).toBe('Ana added 120 files to Photos/2026.');
            expect(element.querySelector('.activity-names')).toBeNull();
            expect(element.querySelector('.recently-added-all')).not.toBeNull();
        });
    });
});
