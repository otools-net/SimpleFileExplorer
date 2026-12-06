import { readPreference, writePreference } from '../../core/browser/preferences';
import { PlaybackSummary } from '../../library/marks/file-mark.models';
import { MenuEntry } from '../../menus/context-menu';

/**
 * What a video or audio file does when it is opened again (agents/docs/features/watched-and-resume.md): `ask` goes on
 * from where it stopped and offers to start over for a moment, `always` goes on without a word, `never` starts from
 * the beginning. Remembered by this browser, as the player's other choices (Play next, Cinema mode). PDFs and books
 * follow it too: they open where they were left unless it is `never` (the reader's page shows where, so no offer).
 */
export type ResumeMode = 'ask' | 'always' | 'never';

const RESUME_KEY = 'sfe.player.resume';

/** A file stopped earlier than this (seconds) starts from the beginning: there is little to go on from. */
export const MIN_RESUME_SECONDS = 10;

export function readResumeMode(): ResumeMode {
    const saved = readPreference(RESUME_KEY);
    return saved === 'always' || saved === 'never' ? saved : 'ask';
}

export function writeResumeMode(mode: ResumeMode): void {
    writePreference(RESUME_KEY, mode);
}

/** Where a file starts: where it stopped, unless the mode is `never`, it was watched or it was hardly started. */
export function resumePosition(saved: PlaybackSummary | null, mode: ResumeMode): number {
    if (mode === 'never' || !saved || saved.finished || saved.position < MIN_RESUME_SECONDS) return 0;
    return saved.position;
}

/** Resume where I left off ▸ the three modes, the one chosen checked. */
export function resumeEntry(mode: ResumeMode, choose: (mode: ResumeMode) => void): MenuEntry {
    const choices: [ResumeMode, string, string][] = [
        [
            'ask',
            $localize`Yes, and offer to start over`,
            $localize`Go on from where you stopped, and show a Start over button for a few seconds.`,
        ],
        ['always', $localize`Yes, without asking`, $localize`Go on from where you stopped, without a button.`],
        ['never', $localize`No, start from the beginning`, $localize`Always start files from the beginning.`],
    ];
    return {
        id: 'resume',
        label: $localize`Resume where I left off`,
        icon: 'play',
        title: $localize`Choose whether videos, audio files and documents go on from where you stopped them. \
This browser remembers your choice.`,
        submenu: () =>
            choices.map(([value, label, title]) => ({
                id: `resume-${value}`,
                label,
                icon: 'play',
                title,
                checked: value === mode,
                run: () => choose(value),
            })),
    };
}

/** Resume where I left off ▸ for a document in the viewer: the mode this browser stored, read when it opens. */
export function storedResumeEntry(): MenuEntry {
    const entry = resumeEntry(readResumeMode(), writeResumeMode);
    return { ...entry, submenu: () => resumeEntry(readResumeMode(), writeResumeMode).submenu?.() ?? [] };
}
