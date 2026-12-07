import { LibraryItem } from '../../core/models/models';
import { baseName } from '../../core/paths';
import { readPreference, writePreference } from '../../core/browser/preferences';
import { QUEUE_KEY } from './mini-player-shell';
import { EMPTY_QUEUE, newTracks, QueueState, RepeatMode } from './queue-tracks';
import { FolderSource } from './folder-source';

/** Paths kept at most: the tracks around the one playing. */
export const MAX_KEPT = 500;

/** What this browser keeps of the queue: paths only, never names, tags or anything else the server told. */
export interface KeptQueue {
    v: 1;
    paths: string[];
    index: number;
    /** Where the track playing was, in seconds. */
    position: number;
    shuffle: boolean;
    repeat: RepeatMode;
    /** The folder whose further pages the queue still loads (Play folder). */
    source: FolderSource | null;
}

/** The queue as this browser keeps it; the tracks after the one playing first when there are too many. */
export function keptQueue(state: QueueState, position: number, source: FolderSource | null): KeptQueue {
    const start = Math.max(0, Math.min(state.index - 50, state.tracks.length - MAX_KEPT));
    const tracks = state.tracks.slice(start, start + MAX_KEPT);
    return {
        v: 1,
        paths: tracks.map((track) => track.item.path),
        index: state.index - start,
        position: Math.max(0, Math.round(position)),
        shuffle: state.shuffle,
        repeat: state.repeat,
        source,
    };
}

export function writeKeptQueue(kept: KeptQueue | null): void {
    if (!kept) {
        try {
            localStorage.removeItem(QUEUE_KEY);
        } catch {
            // Storage refused: nothing was kept either.
        }
        return;
    }
    writePreference(QUEUE_KEY, JSON.stringify(kept));
}

/** The queue kept by this browser, its tracks known by their paths only; null when none (or not readable). */
export function readKeptQueue(): { state: QueueState; position: number; source: FolderSource | null } | null {
    const kept = parse(readPreference(QUEUE_KEY));
    if (!kept) return null;
    const items = kept.paths.map(trackItem);
    const tracks = newTracks(EMPTY_QUEUE, items);
    const index = Math.min(Math.max(-1, Math.trunc(kept.index)), tracks.length - 1);
    const repeat: RepeatMode = ['off', 'all', 'one'].includes(kept.repeat) ? kept.repeat : 'off';
    return {
        state: { tracks, index, shuffle: kept.shuffle === true, repeat },
        position: Number.isFinite(kept.position) ? Math.max(0, kept.position) : 0,
        source: kept.source && typeof kept.source.path === 'string' ? kept.source : null,
    };
}

/** An audio file known by its path only (its name shown until the server tells more). */
export function trackItem(path: string): LibraryItem {
    const name = baseName(path);
    const dot = name.lastIndexOf('.');
    return {
        name,
        path,
        kind: 'audio',
        extension: dot > 0 ? name.slice(dot + 1).toLowerCase() : null,
        size: null,
        modified: null,
    };
}

function parse(text: string | null): KeptQueue | null {
    if (!text) return null;
    try {
        const kept = JSON.parse(text) as KeptQueue;
        const valid = kept?.v === 1 && Array.isArray(kept.paths) && kept.paths.every((p) => typeof p === 'string');
        return valid && kept.paths.length ? kept : null;
    } catch {
        return null;
    }
}
