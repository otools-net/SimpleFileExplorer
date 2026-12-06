import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../testing/fakes';
import { SimilarPictureApi } from './similar-picture-api';
import { SimilarPicturesPanelComponent } from './similar-pictures-panel.component';
import { SimilarPictureResults } from './tracking.models';

let api: ApiMock;
let toasts: ToastService;
const pictures = { find: vi.fn(), compare: vi.fn(), remove: vi.fn() };

beforeEach(async () => {
    localStorage.clear();
    api = mockApi();
    for (const mock of Object.values(pictures)) mock.mockReset();
    TestBed.configureTestingModule({
        providers: testProviders(api, { provide: SimilarPictureApi, useValue: pictures }),
    });
    await loadConfig(api);
    toasts = TestBed.inject(ToastService);
});

afterEach(() => vi.restoreAllMocks());

const buttonNamed = (root: HTMLElement, label: string) =>
    [...root.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent!.trim() === label);
const statusText = (root: HTMLElement) => root.querySelector('.settings-status-text')!.textContent!;
const detailText = (root: HTMLElement) => root.querySelector('sfe-status-box .field-hint')!.textContent!;

describe('SimilarPicturesPanelComponent', () => {
    let fixture: ComponentFixture<SimilarPicturesPanelComponent>;
    let element: HTMLElement;

    const run = (
        state: SimilarPictureResults['status']['state'],
        overrides: Partial<SimilarPictureResults['status']> = {},
    ) => ({ state, checked: 0, total: 0, started: null, finished: null, message: null, ...overrides });
    const results = (overrides: Partial<SimilarPictureResults> = {}): SimilarPictureResults => ({
        path: '',
        status: run('completed', { finished: '2026-10-10T10:00:00Z' }),
        summary: { groups: 1, files: 3, wastedBytes: 2048, compared: 40, waiting: 0, minimumPercent: 90 },
        groups: [
            {
                count: 3,
                wastedBytes: 2048,
                pictures: [
                    { file: item('Photos/sunset.jpg', { size: 4096 }), match: null, width: 4000, height: 3000 },
                    { file: item('Inbox/sunset small.jpg', { size: 1024 }), match: 93, width: 2000, height: 1500 },
                    { file: item('Inbox/IMG_1.jpg', { size: 1024 }), match: 100, width: null, height: null },
                ],
            },
        ],
        hasMore: false,
        next: null,
        thumbnailsAvailable: true,
        canRemove: true,
        removesPermanently: false,
        ...overrides,
    });

    async function create(answer: SimilarPictureResults): Promise<void> {
        pictures.find.mockResolvedValue(answer);
        fixture = TestBed.createComponent(SimilarPicturesPanelComponent);
        fixture.componentRef.setInput('isOpen', true);
        element = fixture.nativeElement;
        await fixture.componentInstance.load();
        fixture.detectChanges();
    }

    it('sums up the last comparison and shows each picture with its likeness', async () => {
        await create(results());

        expect(statusText(element)).toBe(
            '1 group of similar pictures in the library: 2 KB more than the biggest of each.',
        );
        expect(detailText(element)).toContain('40 pictures were compared.');
        expect(detailText(element)).toContain('Pictures are listed when they are at least 90% alike.');
        const rows = [...element.querySelectorAll('li.tracking-row')].map((row) => row.textContent!);
        expect(rows[0]).toContain('Reference');
        expect(rows[0]).toContain('4000 × 3000');
        expect(rows[1]).toContain('93% alike');
        expect(fixture.componentInstance.badge()).toBe('1');
    });

    it('says how many pictures wait for their fingerprint, and when thumbnails are off', async () => {
        await create(
            results({
                summary: { groups: 0, files: 0, wastedBytes: 0, compared: 5, waiting: 12, minimumPercent: 90 },
                groups: [],
                thumbnailsAvailable: false,
            }),
        );

        expect(statusText(element)).toBe('No similar pictures in the library.');
        expect(detailText(element)).toContain('12 pictures had no fingerprint yet.');
        expect(detailText(element)).toContain('Thumbnails are turned off or ffmpeg can');
    });

    it('says when nothing was compared yet', async () => {
        await create(results({ status: run('idle'), summary: null, groups: [] }));

        expect(statusText(element)).toBe('The pictures have not been compared since SFE started.');
    });

    it('removes a picture for one of its group, with an Undo', async () => {
        const success = vi.spyOn(toasts, 'success');
        await create(results());
        pictures.remove.mockResolvedValue({ removed: 'Inbox/IMG_1.jpg', kept: { path: '', tags: [] }, trashId: 7 });

        const row = element.querySelectorAll<HTMLElement>('li.tracking-row')[2];
        buttonNamed(row, 'Remove')!.click();
        fixture.detectChanges();
        const select = row.querySelector<HTMLSelectElement>('select.tracking-keep')!;
        expect([...select.options].map((o) => o.value)).toEqual(['Photos/sunset.jpg', 'Inbox/sunset small.jpg']);
        buttonNamed(row, 'Move to trash')!.click();
        await settle();
        fixture.detectChanges();

        expect(pictures.remove).toHaveBeenCalledWith('Inbox/IMG_1.jpg', 'Photos/sunset.jpg');
        expect(element.querySelectorAll('li.tracking-row').length).toBe(2);
        expect(success.mock.calls[0][0]).toContain('is in the trash');
    });

    it('shows no Remove button when removing is off', async () => {
        await create(results({ canRemove: false }));

        expect(buttonNamed(element, 'Remove')).toBeUndefined();
    });

    it('starts a comparison, reporting a refusal', async () => {
        const error = vi.spyOn(toasts, 'error');
        await create(results());
        pictures.compare.mockRejectedValue(new ApiError(500, 'Boom'));

        await fixture.componentInstance['compare']();

        expect(error).toHaveBeenCalledWith('Could not compare the pictures: Boom');
        expect(pictures.find).toHaveBeenCalledTimes(2);
    });
});
