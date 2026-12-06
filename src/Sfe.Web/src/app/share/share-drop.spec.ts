import { signal } from '@angular/core';
import { ApiError } from '../core/api/api-error';
import { SharedSummary, SharedUpload } from './share.models';
import { ShareDrop } from './share-drop';
import { ShareSession } from './share-session';
import { SharedApi } from './shared-api';

function summary(maxFileBytes: number | null = null): SharedSummary {
    return {
        id: 3,
        name: 'Inbox',
        kind: 'drop',
        allowDownload: false,
        showSubfolders: false,
        downloadsLeft: null,
        expires: null,
        itemCount: 0,
        file: null,
        maxFileBytes,
    };
}

/** A session that calls straight through, and an api that receives every chunk. */
function setUp(maxFileBytes: number | null = null) {
    const session = {
        share: signal(summary(maxFileBytes)),
        call: <T>(request: (id: number) => Promise<T>) => request(3),
    } as unknown as ShareSession;
    const started: string[] = [];
    const api = {
        startUpload: vi.fn(async (_: number, name: string, size: number): Promise<SharedUpload> => {
            started.push(name);
            return { id: `u-${name}`, size, received: 0 };
        }),
        sendChunk: vi.fn(
            async (_: number, id: string, offset: number, chunk: { bytes: Blob }): Promise<SharedUpload> => ({
                id,
                size: 0,
                received: offset + chunk.bytes.size,
            }),
        ),
        finishUpload: vi.fn(async () => null),
        cancelUpload: vi.fn(async () => null),
    };
    const drop = new ShareDrop(api as unknown as SharedApi, session, async () => {});
    return { drop, api, started };
}

const file = (name: string, size: number) => new File([new Uint8Array(size)], name);

async function settled(drop: ShareDrop): Promise<void> {
    for (let i = 0; i < 50 && drop.busy(); i++) await new Promise((resolve) => setTimeout(resolve));
}

describe('ShareDrop', () => {
    it('sends each file by its name, in chunks, then finishes it', async () => {
        const { drop, api, started } = setUp();

        drop.add([file('a.jpg', 10), file('b.jpg', 0)]);
        await settled(drop);

        expect(started).toEqual(['a.jpg', 'b.jpg']);
        expect(api.sendChunk).toHaveBeenCalledTimes(1);
        expect(api.finishUpload).toHaveBeenCalledTimes(2);
        expect(drop.items().map((i) => i.state)).toEqual(['done', 'done']);
        expect(drop.doneCount()).toBe(2);
    });

    it('fails a file larger than the link takes without sending it', async () => {
        const { drop, started } = setUp(5);

        drop.add([file('big.mov', 6)]);
        await settled(drop);

        expect(started).toEqual([]);
        expect(drop.items()[0].state).toBe('failed');
        expect(drop.items()[0].message).toContain('big.mov');
    });

    it("shows the server's sentence when the link is full, and tries a lost request again", async () => {
        const { drop, api } = setUp();
        api.startUpload
            .mockRejectedValueOnce(new ApiError(409, 'This link can’t take this file.', null, 'drop-full'))
            .mockRejectedValueOnce(new ApiError(0, 'The server is not reachable'));

        drop.add([file('one.txt', 1)]);
        await settled(drop);
        drop.add([file('two.txt', 1)]);
        await settled(drop);

        expect(drop.items()[0]).toMatchObject({ state: 'failed', message: 'This link can’t take this file.' });
        expect(drop.items()[1].state).toBe('done');
    });

    it('goes on from the offset the server has after a reply was lost', async () => {
        const { drop, api } = setUp();
        api.sendChunk.mockResolvedValueOnce({ id: 'u-x', size: 10, received: 4 });

        drop.add([file('x.bin', 10)]);
        await settled(drop);

        expect(api.sendChunk.mock.calls.map((call) => call[2])).toEqual([0, 4]);
        expect(drop.items()[0].state).toBe('done');
    });

    it('cancels a file on the server, sends it again on request, and clears the finished ones', async () => {
        const { drop, api } = setUp();
        let release: () => void = () => {};
        api.finishUpload.mockImplementationOnce(() => new Promise((resolve) => (release = () => resolve(null))));

        drop.add([file('slow.txt', 1)]);
        await new Promise((resolve) => setTimeout(resolve));
        const item = drop.items()[0];
        drop.cancel(item);
        release();
        await settled(drop);
        const cancelled = item.state;
        drop.retry(item);
        await settled(drop);
        drop.clearFinished();

        expect(cancelled).toBe('cancelled');
        expect(api.cancelUpload).toHaveBeenCalledWith(3, 'u-slow.txt');
        expect(drop.items()).toEqual([]);
    });
});
