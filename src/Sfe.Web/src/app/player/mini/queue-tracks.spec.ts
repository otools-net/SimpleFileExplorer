import { LibraryItem } from '../../core/models/models';
import {
    appended,
    EMPTY_QUEUE,
    insertedNext,
    moved,
    nextRepeat,
    QueueState,
    removed,
    replaced,
    stepIndex,
    trimmed,
    withRepeat,
    withShuffle,
} from './queue-tracks';

const song = (name: string): LibraryItem => ({
    name: `${name}.mp3`,
    path: `Music/${name}.mp3`,
    kind: 'audio',
    extension: 'mp3',
    size: 1,
    modified: null,
});

const names = (state: QueueState) => state.tracks.map((track) => track.item.name.replace('.mp3', ''));
const playing = (state: QueueState) => names(state)[state.index];
/** Always the last place: a "random" order that reverses what it shuffles. */
const last = () => 0.999;

describe('queue tracks', () => {
    const abc = () => replaced(EMPTY_QUEUE, ['a', 'b', 'c'].map(song));

    it('starts a queue at the track asked, or has none playing when empty', () => {
        const state = replaced(EMPTY_QUEUE, ['a', 'b', 'c'].map(song), 1);
        expect(playing(state)).toBe('b');
        expect(replaced(EMPTY_QUEUE, []).index).toBe(-1);
    });

    it('adds at the end, and puts "play next" right after the track playing in their order', () => {
        let state = appended(abc(), [song('d')]);
        state = insertedNext(state, [song('x'), song('y')]);
        expect(names(state)).toEqual(['a', 'x', 'y', 'b', 'c', 'd']);
        expect(playing(state)).toBe('a');
    });

    it('keeps the track playing when another one is removed or moved', () => {
        let state = { ...abc(), index: 1 };
        state = removed(state, state.tracks[0].key);
        expect(names(state)).toEqual(['b', 'c']);
        expect(playing(state)).toBe('b');
        state = moved(state, state.tracks[1].key, -1);
        expect(names(state)).toEqual(['c', 'b']);
        expect(playing(state)).toBe('b');
    });

    it('goes on with the next track when the one playing is removed, and none after the last', () => {
        const state = { ...abc(), index: 2 };
        expect(playing(removed({ ...abc(), index: 1 }, abc().tracks[0].key))).toBeDefined();
        const middle = { ...abc(), index: 1 };
        expect(playing(removed(middle, middle.tracks[1].key))).toBe('c');
        expect(removed(state, state.tracks[2].key).index).toBe(-1);
    });

    it('moves within the queue only', () => {
        const state = abc();
        expect(moved(state, state.tracks[0].key, -1)).toBe(state);
        expect(names(moved(state, state.tracks[0].key, 10))).toEqual(['b', 'c', 'a']);
    });

    it('shuffles only the tracks after the one playing, and puts them back in order when turned off', () => {
        let state = replaced(EMPTY_QUEUE, ['a', 'b', 'c', 'd', 'e'].map(song), 1);
        state = withShuffle(state, true, () => 0);
        expect(names(state).slice(0, 2)).toEqual(['a', 'b']);
        expect(names(state).slice(2).sort()).toEqual(['c', 'd', 'e']);
        expect(names(state).slice(2)).not.toEqual(['c', 'd', 'e']);
        state = { ...state, index: 3 };
        const played = names(state).slice(0, 4);
        state = withShuffle(state, false);
        expect(names(state).slice(0, 4)).toEqual(played);
        expect(state.shuffle).toBe(false);
    });

    it('spreads tracks added while shuffling among those not played yet', () => {
        let state = withShuffle({ ...abc(), index: 1 }, true, last);
        state = appended(state, [song('d')], () => 0);
        expect(names(state).slice(0, 2)).toEqual(['a', 'b']);
        expect(names(state)[2]).toBe('d');
    });

    it('steps to the next and previous tracks, stopping at the ends unless repeating', () => {
        const state = { ...abc(), index: 2 };
        expect(stepIndex(state, 1)).toBeNull();
        expect(stepIndex(state, -1)).toBe(1);
        expect(stepIndex(withRepeat(state, 'all'), 1)).toBe(0);
        expect(stepIndex(withRepeat({ ...state, index: 0 }, 'all'), -1)).toBe(2);
        expect(stepIndex(withRepeat(state, 'one'), 1, true)).toBe(2);
        expect(stepIndex(withRepeat(state, 'one'), 1)).toBe(0);
        expect(stepIndex(EMPTY_QUEUE, 1)).toBeNull();
    });

    it('cycles repeat off, all, one', () => {
        expect(nextRepeat('off')).toBe('all');
        expect(nextRepeat('all')).toBe('one');
        expect(nextRepeat('one')).toBe('off');
    });

    it('drops tracks played long ago past the largest queue, never the ones around the track playing', () => {
        const many = replaced(
            EMPTY_QUEUE,
            Array.from({ length: 20 }, (_, i) => song(`t${i}`)),
            15,
        );
        const state = trimmed(many, 10, 2);
        expect(state.tracks.length).toBe(10);
        expect(playing(state)).toBe('t15');
        expect(trimmed({ ...many, index: 1 }, 10, 2).tracks.length).toBe(20);
    });
});
