import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
    ALL_RIGHTS,
    ApiMock,
    buttonNamed,
    fakeConfig,
    item,
    loadConfig,
    mockApi,
    settle,
    testProviders,
    type,
} from '../../testing/fakes';
import { ApiError } from '../core/api/api.service';
import { DirectoryListing, LibraryItem } from '../core/models/models';
import { SyncCounts, SyncJobView, SyncListItem, SyncRunView } from '../core/models/sync.models';
import { ToastService } from '../core/feedback/toast.service';
import { SyncJobsComponent } from './sync-jobs.component';
import { deletesHeld, itemDetail, limitOf, patternsOf, runText } from './sync-texts';

function counts(overrides: Partial<SyncCounts> = {}): SyncCounts {
    return {
        copied: 0,
        replaced: 0,
        adopted: 0,
        unchanged: 0,
        conflicts: 0,
        failed: 0,
        leftOut: 0,
        deleted: 0,
        excluded: 0,
        problems: [],
        ...overrides,
    };
}

function run(overrides: Partial<SyncRunView> = {}): SyncRunView {
    return {
        started: '2026-11-29T10:00:00Z',
        folder: null,
        bytesDone: 0,
        bytesTotal: 0,
        dryRun: false,
        cancelling: false,
        counts: counts(),
        ...overrides,
    };
}

function job(overrides: Partial<SyncJobView> = {}): SyncJobView {
    return {
        id: 1,
        name: 'Photos to backup',
        source: { connection: null, path: 'Photos' },
        target: { connection: null, path: 'Backup' },
        mode: 'copy',
        forGoodAllowed: false,
        exclusions: [],
        deleteLimitPercent: null,
        deleteLimitCount: null,
        lastSourceFiles: null,
        ownerId: 1,
        created: '2026-11-29T09:00:00Z',
        updated: '2026-11-29T09:00:00Z',
        lastRun: null,
        lastSummary: null,
        run: null,
        schedules: 0,
        nextRun: null,
        ...overrides,
    };
}

function listing(path: string, items: LibraryItem[]): DirectoryListing {
    return {
        path,
        name: path.split('/').pop()!,
        parentPath: '',
        items,
        offset: 0,
        limit: 200,
        total: items.length,
        directoryCount: items.length,
        fileCount: 0,
        access: null,
    };
}

const line = (action: SyncListItem['action'], path: string): SyncListItem => ({
    action,
    path,
    folder: false,
    size: 2048,
    files: null,
});

describe('sync texts', () => {
    it('says a run going on, a dry run, a stop', () => {
        const going = run({ folder: '2024', counts: counts({ copied: 2, replaced: 1, unchanged: 4, failed: 1 }) });
        expect(runText(going)).toBe('3 files written, 4 already there, 1 problem in 2024');
        expect(runText(run({ dryRun: true }))).toBe('Dry run: 0 files to write, 0 already there');
        expect(runText(run({ cancelling: true }))).toContain('Stopping…');
    });

    it('reads the patterns and limits typed', () => {
        expect(patternsOf(' *.tmp \n\n Thumbs.db')).toEqual(['*.tmp', 'Thumbs.db']);
        expect(limitOf(' ')).toBeNull();
        expect(limitOf('20')).toBe(20);
    });

    it('tells a folder of a dry run by its files, and deletes held by the summary', () => {
        expect(itemDetail({ action: 'delete', path: 'Old', folder: true, size: null, files: 3 })).toBe(
            'Folder of 3 files',
        );
        expect(deletesHeld(job({ mode: 'mirror', lastSummary: 'Nothing was deleted: too many.' }))).toBe(true);
        expect(deletesHeld(job({ lastSummary: 'Nothing was deleted: too many.' }))).toBe(false);
    });
});

describe('SyncJobsComponent', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<SyncJobsComponent>;
    const el = () => fixture.nativeElement as HTMLElement;
    const rows = () => [...el().querySelectorAll<HTMLElement>('.sync-row')];

    async function create(jobs: SyncJobView[] = [job()]): Promise<void> {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        api.syncJobs.mockResolvedValue(jobs);
        await loadConfig(api, fakeConfig({ rights: ALL_RIGHTS }));
        fixture = TestBed.createComponent(SyncJobsComponent);
        await settle();
    }

    afterEach(() => vi.restoreAllMocks());

    it('lists the jobs with their folders, mode and last result, or their run', async () => {
        await create([
            job({ lastRun: '2026-11-29T10:00:00Z', lastSummary: '3 copied, 0 replaced, 5 already there.' }),
            job({ id: 2, name: 'Mirror', mode: 'mirror', run: run({ counts: counts({ copied: 2 }) }) }),
        ]);

        const [first, second] = rows();
        expect(first.textContent).toContain('Photos to backup');
        expect(first.textContent).toContain('Root › Photos');
        expect(first.textContent).toContain('Root › Backup');
        expect(first.textContent).toContain('Copy the changes');
        expect(first.textContent).toContain('3 copied, 0 replaced, 5 already there.');
        expect(buttonNamed(first, 'Run')).toBeDefined();
        expect(second.textContent).toContain('Mirror');
        expect(second.textContent).toContain('2 files written');
        expect(buttonNamed(second, 'Run')).toBeUndefined();
        api.cancelSyncJob.mockResolvedValue(undefined);
        buttonNamed(second, 'Stop')!.click();
        await settle();
        expect(api.cancelSyncJob).toHaveBeenCalledWith(2);
    });

    it('schedules a job with the schedule form under it, then shows its next run', async () => {
        await create();
        api.previewSchedule.mockResolvedValue({ runs: ['2026-12-01T03:00:00Z'] });
        expect(rows()[0].querySelector('.sync-next')).toBeNull();

        buttonNamed(rows()[0], 'Schedule')!.click();
        await settle(400);
        const form = rows()[0].querySelector('sfe-schedule-form')!;
        expect(form.textContent).toContain('Photos to backup');
        expect(form.querySelector('#schedule-task')).toBeNull();
        expect(api.previewSchedule).toHaveBeenLastCalledWith(
            expect.objectContaining({ task: 'sync', jobId: 1, path: null }),
        );

        api.createSchedule.mockResolvedValue({} as never);
        api.syncJobs.mockResolvedValue([job({ schedules: 1, nextRun: '2026-12-01T03:00:00Z' })]);
        buttonNamed(form as HTMLElement, 'Save')!.click();
        await settle();
        expect(api.createSchedule).toHaveBeenCalledWith(expect.objectContaining({ task: 'sync', jobId: 1 }));
        expect(rows()[0].querySelector('sfe-schedule-form')).toBeNull();
        const next = rows()[0].querySelector('.sync-next')!;
        expect(next.textContent).toContain('Next run');
        expect(next.querySelector('a')!.getAttribute('href')).toBe('/admin?section=tasks&page=schedules');
    });

    it('says when there is no job', async () => {
        await create([]);
        expect(el().textContent).toContain('No sync jobs yet.');
    });

    it('runs a job, tries it, and says why it could not start', async () => {
        await create();
        api.runSyncJob.mockResolvedValueOnce(job({ run: run() }));
        buttonNamed(rows()[0], 'Run')!.click();
        await settle();
        expect(api.runSyncJob).toHaveBeenCalledWith(1, { dryRun: undefined, allowDeletes: undefined });
        expect(rows()[0].textContent).toContain('0 files written');

        api.syncJobs.mockResolvedValue([job()]);
        await fixture.componentInstance['load']();
        await settle();
        const error = vi.spyOn(TestBed.inject(ToastService), 'error');
        api.runSyncJob.mockRejectedValueOnce(new ApiError(409, 'The job is running.'));
        buttonNamed(rows()[0], 'Dry run')!.click();
        await settle();
        expect(api.runSyncJob).toHaveBeenLastCalledWith(1, { dryRun: true, allowDeletes: undefined });
        expect(error).toHaveBeenCalledWith('Could not start “Photos to backup”: The job is running.');
    });

    it('offers to run past the guards once a mirror held its deletes, after asking', async () => {
        await create([job({ mode: 'mirror', lastSummary: 'Nothing was deleted: more than 50 %.' })]);
        const asked = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
        api.runSyncJob.mockResolvedValue(job({ run: run() }));

        buttonNamed(rows()[0], 'Run and delete')!.click();
        await settle();
        expect(api.runSyncJob).not.toHaveBeenCalled();
        buttonNamed(rows()[0], 'Run and delete')!.click();
        await settle();
        expect(asked).toHaveBeenCalledTimes(2);
        expect(api.runSyncJob).toHaveBeenCalledWith(1, { dryRun: undefined, allowDeletes: true });
    });

    it('opens the list of a dry run once it ends', async () => {
        await create([job({ run: run({ dryRun: true }) })]);
        api.syncDryRun.mockResolvedValue({
            ended: '2026-11-29T10:05:00Z',
            summary: '1 to copy.',
            items: [],
            next: null,
        });
        api.syncJobs.mockResolvedValue([job()]);
        await fixture.componentInstance['load']();
        await settle();
        expect(api.syncDryRun).toHaveBeenCalledWith(1, null);
        expect(el().textContent).toContain('Nothing to change: the target is up to date.');
    });

    it('deletes a job after asking', async () => {
        await create();
        vi.spyOn(window, 'confirm').mockReturnValue(true);
        api.deleteSyncJob.mockResolvedValue(undefined);
        api.syncJobs.mockResolvedValue([]);
        buttonNamed(rows()[0], 'Delete')!.click();
        await settle();
        expect(api.deleteSyncJob).toHaveBeenCalledWith(1);
        expect(el().textContent).toContain('No sync jobs yet.');
    });

    it('makes a job: folders picked by opening them, mode, limits and patterns', async () => {
        await create([]);
        api.browse.mockImplementation(async ({ path }) =>
            path === ''
                ? listing('', [item('Photos', { kind: 'directory' }), item('Backup', { kind: 'directory' })])
                : listing(path, []),
        );
        buttonNamed(el(), 'New sync job')!.click();
        await settle();
        type(el().querySelector<HTMLInputElement>('#sync-name')!, 'Photos mirror');
        const source = el().querySelector<HTMLElement>('[data-side="source"]')!;
        buttonNamed(source, 'Photos')!.click();
        await settle();
        buttonNamed(source, 'Done')!.click();
        const target = el().querySelector<HTMLElement>('[data-side="target"]')!;
        buttonNamed(target, 'Change…')!.click();
        await settle();
        buttonNamed(target, 'Backup')!.click();
        await settle();
        el().querySelector<HTMLInputElement>('input[value="mirror"]')!.click();
        await settle();
        type(el().querySelector<HTMLInputElement>('#sync-count')!, '100');
        type(el().querySelector<HTMLTextAreaElement>('#sync-exclusions')!, '*.tmp\n');
        await settle();

        expect(source.textContent).toContain('Root › Photos');
        api.saveSyncJob.mockRejectedValueOnce(
            new ApiError(400, 'Invalid', { 'target.path': ['The two folders must not be one inside the other.'] }),
        );
        buttonNamed(el(), 'Save')!.click();
        await settle();
        expect(el().textContent).toContain('The two folders must not be one inside the other.');

        api.saveSyncJob.mockResolvedValueOnce(job());
        buttonNamed(el(), 'Save')!.click();
        await settle();
        expect(api.saveSyncJob).toHaveBeenLastCalledWith(null, {
            name: 'Photos mirror',
            source: { connection: null, path: 'Photos' },
            target: { connection: null, path: 'Backup' },
            mode: 'mirror',
            forGoodAllowed: false,
            exclusions: ['*.tmp'],
            deleteLimitPercent: null,
            deleteLimitCount: 100,
        });
        expect(api.syncJobs).toHaveBeenCalledTimes(2);
    });

    it('keeps the folders of a job changed, even one that cannot be listed now', async () => {
        await create();
        api.browse.mockImplementation(async ({ path }) => {
            if (path === 'Photos') throw new ApiError(404, 'Not found');
            return listing(path, []);
        });
        buttonNamed(rows()[0], 'Change')!.click();
        await settle();
        const source = el().querySelector<HTMLElement>('[data-side="source"]')!;
        expect(source.textContent).toContain('Root › Photos');
        type(el().querySelector<HTMLInputElement>('#sync-name')!, 'Renamed');
        await settle();
        api.saveSyncJob.mockResolvedValue(job());
        buttonNamed(el(), 'Save')!.click();
        await settle();
        expect(api.saveSyncJob).toHaveBeenCalledWith(
            1,
            expect.objectContaining({
                name: 'Renamed',
                source: { connection: null, path: 'Photos' },
                target: { connection: null, path: 'Backup' },
            }),
        );
    });

    it("shows a dry run's list a page at a time, a page still growing read again", async () => {
        await create();
        api.syncDryRun
            .mockResolvedValueOnce({ ended: null, summary: null, items: [line('copy', 'a.jpg')], next: 40 })
            .mockResolvedValueOnce({ ended: null, summary: null, items: [line('replace', 'b.jpg')], next: null })
            .mockResolvedValueOnce({
                ended: '2026-11-29T10:05:00Z',
                summary: '2 to copy, 1 to replace.',
                items: [line('replace', 'b.jpg'), line('delete', 'c.jpg')],
                next: null,
            });
        buttonNamed(rows()[0], 'Last dry run')!.click();
        await settle();
        expect(el().textContent).toContain('The dry run is still going');
        buttonNamed(el(), 'Show more')!.click();
        await settle();
        buttonNamed(el(), 'Show more')!.click();
        await settle();

        const lines = [...el().querySelectorAll('.sync-dry-list li')].map((li) => li.textContent!.trim());
        expect(lines).toHaveLength(3);
        expect(lines[2]).toContain('Delete');
        expect(api.syncDryRun.mock.calls.map((call) => call[1])).toEqual([null, 40, 40]);
        expect(el().textContent).toContain('2 to copy, 1 to replace.');
        expect(buttonNamed(el(), 'Show more')).toBeUndefined();
    });
});
