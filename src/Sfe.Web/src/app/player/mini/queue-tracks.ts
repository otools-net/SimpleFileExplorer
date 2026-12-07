import { LibraryItem } from '../../core/models/models';

/** What the queue does at the end of a track: stop after the last one, start the queue again, or play it again. */
export type RepeatMode = 'off' | 'all' | 'one';

/** A track of the queue: the same file may be queued twice, so a key of its own tells them apart. */
export interface QueueTrack {
    readonly key: number;
    readonly item: LibraryItem;
    /** Its place in the order without shuffle: turning shuffle off sorts the tracks not played yet by it. */
    readonly seq: number;
}

/** The queue, in the order it plays: `index` is the track playing (-1: none). */
export interface QueueState {
    readonly tracks: readonly QueueTrack[];
    readonly index: number;
    readonly shuffle: boolean;
    readonly repeat: RepeatMode;
}

export const EMPTY_QUEUE: QueueState = { tracks: [], index: -1, shuffle: false, repeat: 'off' };

/** A number from 0 (included) to 1 (excluded), as `Math.random`: given by the tests. */
export type Random = () => number;

let nextKey = 1;

/** New tracks for `items`, numbered after the last one of `state`. */
export function newTracks(state: QueueState, items: readonly LibraryItem[]): QueueTrack[] {
    const start = state.tracks.reduce((max, track) => Math.max(max, track.seq), 0) + 1;
    return items.map((item, i) => ({ key: nextKey++, item, seq: start + i }));
}

/** A queue of `items` only, starting with the one at `start`. */
export function replaced(state: QueueState, items: readonly LibraryItem[], start = 0, random: Random = Math.random) {
    const fresh: QueueState = { ...state, tracks: newTracks(EMPTY_QUEUE, items), index: items.length ? start : -1 };
    return state.shuffle ? shuffledAfter(fresh, fresh.index, random) : fresh;
}

/** `items` added at the end (spread at random among the tracks not played yet when shuffling). */
export function appended(state: QueueState, items: readonly LibraryItem[], random: Random = Math.random): QueueState {
    const added = newTracks(state, items);
    if (!state.shuffle) return { ...state, tracks: [...state.tracks, ...added] };
    const tracks = [...state.tracks];
    for (const track of added) {
        const from = state.index + 1;
        tracks.splice(from + Math.floor(random() * (tracks.length - from + 1)), 0, track);
    }
    return { ...state, tracks };
}

/** `items` played right after the track playing, in their order (at the start when nothing plays). */
export function insertedNext(state: QueueState, items: readonly LibraryItem[]): QueueState {
    const current = state.tracks[state.index];
    const after = current ? current.seq : 0;
    // Between the track playing and the next one in the order without shuffle too.
    const added = items.map((item, i) => ({ key: nextKey++, item, seq: after + (i + 1) / (items.length + 1) }));
    const at = state.index + 1;
    const tracks = [...state.tracks.slice(0, at), ...added, ...state.tracks.slice(at)];
    return { ...state, tracks: renumbered(tracks), index: state.index };
}

/** The track `key` taken out; the one playing stays the one playing (the next one, when it is the one removed). */
export function removed(state: QueueState, key: number): QueueState {
    const at = state.tracks.findIndex((track) => track.key === key);
    if (at < 0) return state;
    const tracks = state.tracks.filter((track) => track.key !== key);
    const index = at < state.index ? state.index - 1 : state.index;
    return { ...state, tracks, index: index < tracks.length ? index : -1 };
}

/** The track `key` moved `by` places (negative: earlier), within the queue. */
export function moved(state: QueueState, key: number, by: number): QueueState {
    const from = state.tracks.findIndex((track) => track.key === key);
    const to = Math.max(0, Math.min(state.tracks.length - 1, from + by));
    if (from < 0 || to === from) return state;
    const tracks = [...state.tracks];
    const [track] = tracks.splice(from, 1);
    tracks.splice(to, 0, track);
    const playing = state.tracks[state.index]?.key;
    return { ...state, tracks: renumbered(tracks), index: tracks.findIndex((t) => t.key === playing) };
}

/**
 * Shuffle on: the tracks after the one playing in a random order (those played stay where they are). Off: those
 * tracks back in the order they had without shuffle.
 */
export function withShuffle(state: QueueState, on: boolean, random: Random = Math.random): QueueState {
    if (on === state.shuffle) return state;
    if (on) return shuffledAfter({ ...state, shuffle: true }, state.index, random);
    const at = state.index + 1;
    const rest = [...state.tracks.slice(at)].sort((a, b) => a.seq - b.seq);
    return { ...state, shuffle: false, tracks: [...state.tracks.slice(0, at), ...rest] };
}

export function withRepeat(state: QueueState, repeat: RepeatMode): QueueState {
    return { ...state, repeat };
}

/** The next repeat mode of the button: off, all, one, off… */
export function nextRepeat(repeat: RepeatMode): RepeatMode {
    return repeat === 'off' ? 'all' : repeat === 'all' ? 'one' : 'off';
}

/**
 * The index to play after a step of `by` (1: next, -1: previous); null when there is none. `ended`: the track played
 * to its end (repeat one plays it again; the element itself loops then, so this is for a skip only).
 */
export function stepIndex(state: QueueState, by: 1 | -1, ended = false): number | null {
    const count = state.tracks.length;
    if (!count) return null;
    if (ended && state.repeat === 'one') return state.index;
    const to = state.index + by;
    if (to >= 0 && to < count) return to;
    if (state.repeat === 'off') return null;
    return (to + count) % count;
}

/**
 * At most `max` tracks: tracks played long ago leave from the start (the queue of a huge folder stays a window that
 * moves on), never the `keepBefore` tracks before the one playing.
 */
export function trimmed(state: QueueState, max: number, keepBefore = 50): QueueState {
    const over = state.tracks.length - max;
    if (over <= 0) return state;
    const drop = Math.min(over, Math.max(0, state.index - keepBefore));
    if (!drop) return state;
    return { ...state, tracks: state.tracks.slice(drop), index: state.index - drop };
}

function shuffledAfter(state: QueueState, index: number, random: Random): QueueState {
    const at = index + 1;
    const rest = [...state.tracks.slice(at)];
    for (let i = rest.length - 1; i > 0; i--) {
        const j = Math.floor(random() * (i + 1));
        [rest[i], rest[j]] = [rest[j], rest[i]];
    }
    return { ...state, tracks: [...state.tracks.slice(0, at), ...rest] };
}

/** Whole numbers again for the order without shuffle, keeping it (`seq` may hold fractions after inserts). */
function renumbered(tracks: QueueTrack[]): QueueTrack[] {
    const order = [...tracks].sort((a, b) => a.seq - b.seq);
    const seqs = new Map(order.map((track, i) => [track.key, i + 1]));
    return tracks.map((track) => ({ ...track, seq: seqs.get(track.key) ?? track.seq }));
}
