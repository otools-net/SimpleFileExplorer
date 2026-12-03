/**
 * Where a key moves the selected cue among the `count` cues shown: ↑ ↓ by one, Page Up / Down by `page`, Home / End
 * to the first and last, kept inside the list; null for a key that doesn't move it. Nothing selected yet (`current`
 * -1): ↑ and ↓ select the first cue, the pages count from it.
 */
export function movedCue(key: string, current: number, count: number, page: number): number | null {
    const moved = step(key, current, count, page);
    return moved === null ? null : Math.max(0, Math.min(count - 1, moved));
}

function step(key: string, current: number, count: number, page: number): number | null {
    switch (key) {
        case 'ArrowDown':
            return current < 0 ? 0 : current + 1;
        case 'ArrowUp':
            return current < 0 ? 0 : current - 1;
        case 'PageDown':
            return Math.max(0, current) + page;
        case 'PageUp':
            return Math.max(0, current) - page;
        case 'Home':
            return 0;
        case 'End':
            return count - 1;
        default:
            return null;
    }
}
