import { Api } from '../../core/api/api.service';
import { ArchiveAnswer, ArchiveListing } from '../format.models';
import { archiveTexts } from './archive-texts';

/** How often the reading of a big archive's list is asked about. */
export const READING_POLL_MS = 600;

/** The server answered with a folder's page. */
export function isListing(answer: ArchiveAnswer): answer is ArchiveListing {
    return 'items' in answer;
}

/** The server is still reading the archive's list (`read`: how far). */
export function isReading(answer: ArchiveAnswer): answer is { read: number } {
    return 'read' in answer;
}

/** Waits `ms`, longer while the tab is hidden (nothing is asked then: battery). */
export function pause(ms: number, signal: AbortSignal): Promise<void> {
    return new Promise((resolve) => {
        const done = () => {
            document.removeEventListener('visibilitychange', check);
            signal.removeEventListener('abort', done);
            resolve();
        };
        const check = () => {
            if (!document.hidden) done();
        };
        signal.addEventListener('abort', done, { once: true });
        setTimeout(() => (document.hidden ? document.addEventListener('visibilitychange', check) : done()), ms);
    });
}

/**
 * Tries `password` on the archive at `path`, waiting while the server reads its list: the unlock it answers, or the
 * problem to show (a wrong password, one tried too often, nothing locked).
 */
export async function tryPassword(
    api: Api,
    path: string,
    password: string,
): Promise<{ unlock: string } | { problem: string }> {
    try {
        for (;;) {
            const answer = await api.unlockArchive(path, password);
            if ('unlock' in answer) return { unlock: answer.unlock };
            if (!('read' in answer)) return { problem: answer.detail ?? archiveTexts.nothingLocked() };
            await pause(READING_POLL_MS, new AbortController().signal);
        }
    } catch (error) {
        return { problem: archiveTexts.passwordProblem(error) };
    }
}
