import { TestBed } from '@angular/core/testing';
import { Api } from '../../core/api/api.service';
import { DirectoryListing, LibraryItem } from '../../core/models/models';
import { MiniPlayerShell, QUEUE_KEY } from './mini-player-shell';
import { PlayQueue } from './play-queue';
import { keptQueue, readKeptQueue } from './queue-storage';
import { EMPTY_QUEUE, replaced } from './queue-tracks';

const file = (name: string, kind: LibraryItem['kind'] = 'audio'): LibraryItem => ({
    name,
    path: `Music/${name}`,
    kind,
    extension: name.split('.').pop() ?? null,
    size: 1,
    modified: null,
});

/** A folder of `count` items: every third one a picture, the others songs. */
function folder(count: number) {
    return Array.from({ length: count }, (_, i) => (i % 3 === 2 ? file(`p${i}.jpg`, 'image') : file(`s${i}.mp3`)));
}

describe('PlayQueue', () => {
    let items: LibraryItem[];
    let browse: ReturnType<typeof vi.fn>;

    beforeEach(() => {
        items = folder(500);
        browse = vi.fn(async ({ offset, limit }: { offset: number; limit: number }) => {
            const page: Partial<DirectoryListing> = { items: items.slice(offset, offset + limit), total: items.length };
            return page;
        });
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: { browse, properties: vi.fn() } }] });
    });

    const queue = () => TestBed.inject(PlayQueue);
    const names = () =>
        queue()
            .tracks()
            .map((track) => track.item.name);

    it('plays a folder a page at a time: the next page comes when few tracks are left', async () => {
        await queue().playFolder('Music');
        expect(browse).toHaveBeenCalledTimes(1);
        expect(browse.mock.calls[0][0]).toMatchObject({ path: 'Music', offset: 0, limit: 200 });
        expect(names().every((name) => name.endsWith('.mp3'))).toBe(true);
        const firstPage = names().length;
        expect(queue().start()?.track.item.name).toBe('s0.mp3');
        expect(TestBed.inject(MiniPlayerShell).playing()).toBe(true);

        for (let i = 0; i < firstPage - 3; i++) await queue().step(1);
        await vi.waitFor(() => expect(browse).toHaveBeenCalledTimes(2));
        expect(browse.mock.calls[1][0]).toMatchObject({ offset: 200 });
        await vi.waitFor(() => expect(names().length).toBeGreaterThan(firstPage));
    });

    it('says so when the folder holds no audio file', async () => {
        items = [file('a.jpg', 'image')];
        await queue().playFolder('Music');
        expect(queue().start()).toBeNull();
    });

    it('adds and plays next, starting when nothing played', () => {
        queue().add([file('a.mp3'), file('pic.jpg', 'image')]);
        expect(names()).toEqual(['a.mp3']);
        expect(queue().start()?.track.item.name).toBe('a.mp3');
        queue().add([file('c.mp3')]);
        queue().playNext([file('b.mp3')]);
        expect(names()).toEqual(['a.mp3', 'b.mp3', 'c.mp3']);
    });

    it('starts again from the first track with repeat all, and stops after the last one without', async () => {
        queue().add([file('a.mp3'), file('b.mp3')]);
        await queue().step(1, true);
        await queue().step(1, true);
        expect(queue().index()).toBe(1);
        queue().cycleRepeat();
        await queue().step(1, true);
        expect(queue().index()).toBe(0);
    });

    it('keeps only the paths of the queue in this browser, and finds it again', () => {
        queue().add([file('a.mp3'), file('b.mp3')]);
        queue().select(queue().tracks()[1].key);
        const kept = JSON.parse(localStorage.getItem(QUEUE_KEY) ?? '{}');
        expect(kept.paths).toEqual(['Music/a.mp3', 'Music/b.mp3']);
        expect(kept.index).toBe(1);
        expect(Object.keys(kept).sort()).toEqual(['index', 'paths', 'position', 'repeat', 'shuffle', 'source', 'v']);
        const found = readKeptQueue();
        expect(found?.state.tracks.map((track) => track.item.name)).toEqual(['a.mp3', 'b.mp3']);
        expect(found?.state.index).toBe(1);
    });

    it('comes back paused at the place kept after a reload', () => {
        const state = replaced(EMPTY_QUEUE, [file('a.mp3'), file('b.mp3')], 1);
        localStorage.setItem(QUEUE_KEY, JSON.stringify(keptQueue(state, 42.4, null)));
        const start = queue().start();
        expect(start?.track.item.path).toBe('Music/b.mp3');
        expect(start?.at).toBe(42);
        expect(start?.autoplay).toBe(false);
    });

    it('forgets the queue when closed', () => {
        queue().add([file('a.mp3')]);
        queue().clear();
        expect(localStorage.getItem(QUEUE_KEY)).toBeNull();
        expect(TestBed.inject(MiniPlayerShell).shown()).toBe(false);
    });

    it("ignores a kept queue it can't read", () => {
        localStorage.setItem(QUEUE_KEY, '{"v":2}');
        expect(readKeptQueue()).toBeNull();
        localStorage.setItem(QUEUE_KEY, 'not json');
        expect(readKeptQueue()).toBeNull();
    });
});
