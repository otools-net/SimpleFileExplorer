import { FileJobView } from '../file.models';

/** Seconds without new bytes after which a running job says it is waiting for them. */
export const STALL_SECONDS = 10;
/** Seconds after the last new bytes during which a job counts as moving them (its bar's stripes slide). */
const MOVING_SECONDS = 3;

/** Whether a running job's bytes arrive: `moving`, `stalled` (none for a while), or neither (nothing measured). */
export type JobPace = 'moving' | 'stalled' | null;

interface Seen {
    /** When its bytes were first seen moving, and how many then: its speed since. */
    start: { at: number; bytes: number };
    /** When its bytes last changed, and to what. */
    last: { at: number; bytes: number };
}

/**
 * What the operations panel knows of each job's bytes between two looks (move-and-copy.md): a copy of one big file can
 * take minutes, and a steady speed reads the same each time, so the panel shows the bytes moving (`pace`) and says so
 * when none arrive for a while. Fed each time a job is shown; `now` in milliseconds.
 */
export class JobActivity {
    private readonly jobs = new Map<number, Seen>();

    /** Records the job's bytes as seen at `now`; nothing for a job that counts no bytes or is not running. */
    see(job: FileJobView, now: number): void {
        if (job.state !== 'running' || !job.bytesTotal || !job.bytesDone) return;
        const seen = this.jobs.get(job.id);
        if (!seen) {
            this.jobs.set(job.id, {
                start: { at: now, bytes: job.bytesDone },
                last: { at: now, bytes: job.bytesDone },
            });
            return;
        }
        if (job.bytesDone !== seen.last.bytes) seen.last = { at: now, bytes: job.bytesDone };
    }

    /** Moving while new bytes came in the last few seconds; stalled after STALL_SECONDS without. */
    pace(job: FileJobView, now: number): JobPace {
        const seen = this.jobs.get(job.id);
        if (job.state !== 'running' || !seen) return null;
        const quiet = (now - seen.last.at) / 1000;
        if (quiet >= STALL_SECONDS) return 'stalled';
        return quiet < MOVING_SECONDS ? 'moving' : null;
    }

    /** Whole seconds since the job's bytes last changed. */
    quietSeconds(job: FileJobView, now: number): number {
        const seen = this.jobs.get(job.id);
        return seen ? Math.floor((now - seen.last.at) / 1000) : 0;
    }

    /** Bytes per second since its bytes started moving; null before two looks a second apart. */
    speed(job: FileJobView, now: number): number | null {
        const seen = this.jobs.get(job.id);
        if (!seen) return null;
        const seconds = (seen.last.at - seen.start.at) / 1000;
        return seconds >= 1 ? (seen.last.bytes - seen.start.bytes) / seconds : null;
    }

    /** When its bytes were first seen moving (for the time left). */
    start(job: FileJobView): { at: number; bytes: number } | undefined {
        return this.jobs.get(job.id)?.start;
    }
}
