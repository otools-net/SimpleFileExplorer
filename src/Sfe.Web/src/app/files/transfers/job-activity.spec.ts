import { FileJobView } from '../file.models';
import { JobActivity } from './job-activity';

function job(bytesDone: number, state: FileJobView['state'] = 'running'): FileJobView {
    return {
        id: 4,
        kind: 'copy',
        state,
        target: 'Backups',
        total: 1,
        done: 0,
        bytesTotal: 4000,
        bytesDone,
        current: 'Holidays.mkv',
        conflict: null,
        results: [],
    } as unknown as FileJobView;
}

describe('JobActivity', () => {
    it('is moving while new bytes arrive, then stalled after ten seconds without, then moving again', () => {
        const activity = new JobActivity();
        activity.see(job(100), 0);
        expect(activity.pace(job(100), 0)).toBe('moving');
        activity.see(job(400), 2000);
        expect(activity.speed(job(400), 2000)).toBe(150);
        // A steady speed reads the same each time: the bytes still change, so it still moves.
        activity.see(job(700), 4000);
        expect(activity.pace(job(700), 4500)).toBe('moving');
        expect(activity.pace(job(700), 8000)).toBeNull();
        activity.see(job(700), 14_000);
        expect(activity.pace(job(700), 14_000)).toBe('stalled');
        expect(activity.quietSeconds(job(700), 16_500)).toBe(12);
        activity.see(job(900), 17_000);
        expect(activity.pace(job(900), 17_000)).toBe('moving');
    });

    it('measures nothing before the bytes move, nor for a job that has ended', () => {
        const activity = new JobActivity();
        activity.see(job(0), 0);
        expect(activity.pace(job(0), 0)).toBeNull();
        expect(activity.speed(job(0), 0)).toBeNull();
        activity.see(job(100), 1000);
        expect(activity.pace(job(100, 'completed'), 30_000)).toBeNull();
    });
});
