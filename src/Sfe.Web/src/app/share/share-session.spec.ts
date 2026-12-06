import { ApiError } from '../core/api/api-error';
import { SharedOpened, SharedSummary } from './share.models';
import { ShareSession } from './share-session';
import { SharedApi } from './shared-api';

function summary(id = 7): SharedSummary {
    return {
        id,
        name: 'Holidays',
        kind: 'folder',
        allowDownload: true,
        showSubfolders: true,
        downloadsLeft: null,
        expires: null,
        itemCount: 0,
        file: null,
    };
}

/** A SharedApi whose `open` answers the given answers in turn (an Error is thrown). */
function fakeApi(...answers: (SharedOpened | Error)[]) {
    const open = vi.fn(async () => {
        const answer = answers.shift();
        if (!answer) throw new Error('no more answers');
        if (answer instanceof Error) throw answer;
        return answer;
    });
    return { api: { open, summary: vi.fn() } as unknown as SharedApi, open };
}

const opened = (share = summary()): SharedOpened => ({ needsPassword: false, share });
const needsPassword: SharedOpened = { needsPassword: true, share: null };
const gone = () => new ApiError(404, 'Nothing was found at this link.', null, 'share-gone');

describe('ShareSession', () => {
    it('shows the share once its link opens', async () => {
        const { api } = fakeApi(opened());
        const session = new ShareSession(api, 'token');

        await session.start();

        expect(session.state()).toBe('ready');
        expect(session.share()?.name).toBe('Holidays');
    });

    it('says the share is gone without asking the server when the address holds no token', async () => {
        const { api, open } = fakeApi();
        const session = new ShareSession(api, null);

        await session.start();

        expect(session.state()).toBe('gone');
        expect(open).not.toHaveBeenCalled();
    });

    it('asks the password, then opens with it; a wrong one is said', async () => {
        const wrong = new ApiError(403, 'The password is wrong.', null, 'wrong-password');
        const { api, open } = fakeApi(needsPassword, wrong, opened());
        const session = new ShareSession(api, 'token');

        await session.start();
        expect(session.state()).toBe('password');
        expect(session.passwordReason()).toBe('first');
        await session.submitPassword('nope');
        expect(session.state()).toBe('password');
        expect(session.passwordReason()).toBe('wrong');
        await session.submitPassword('right one');

        expect(session.state()).toBe('ready');
        expect(open).toHaveBeenLastCalledWith('token', 'right one');
    });

    it('shows one page for a link that opens nothing, another for too many tries', async () => {
        const goneSession = new ShareSession(fakeApi(gone()).api, 'token');
        const busySession = new ShareSession(fakeApi(new ApiError(429, 'Too many')).api, 'token');

        await goneSession.start();
        await busySession.start();

        expect(goneSession.state()).toBe('gone');
        expect(busySession.state()).toBe('busy');
    });

    it('opens the link again once when a call answers 404 (the pass ended), then calls again', async () => {
        const { api, open } = fakeApi(opened(), opened());
        const session = new ShareSession(api, 'token');
        await session.start();
        const request = vi.fn().mockRejectedValueOnce(gone()).mockResolvedValueOnce('page');

        const answer = await session.call(request);

        expect(answer).toBe('page');
        expect(open).toHaveBeenCalledTimes(2);
        expect(request).toHaveBeenCalledTimes(2);
        expect(session.state()).toBe('ready');
    });

    it('asks the password again when the link it opens again has one', async () => {
        const { api } = fakeApi(opened(), needsPassword);
        const session = new ShareSession(api, 'token');
        await session.start();

        const error = await session.call(() => Promise.reject(gone())).catch((e: unknown) => e);

        expect(error).toBeInstanceOf(ApiError);
        expect(session.state()).toBe('password');
        expect(session.passwordReason()).toBe('again');
    });

    it('shows the gone page when the link opened again opens nothing', async () => {
        const { api } = fakeApi(opened(), gone());
        const session = new ShareSession(api, 'token');
        await session.start();

        await session.call(() => Promise.reject(gone())).catch(() => undefined);

        expect(session.state()).toBe('gone');
    });

    it('leaves the page as it is for another refusal of a call', async () => {
        const { api, open } = fakeApi(opened());
        const session = new ShareSession(api, 'token');
        await session.start();

        const refusal = new ApiError(403, 'Downloads are off', null, 'downloads-off');
        await expect(session.call(() => Promise.reject(refusal))).rejects.toBe(refusal);

        expect(session.state()).toBe('ready');
        expect(open).toHaveBeenCalledTimes(1);
    });

    it('tells a file that failed to load that its pass was renewed, after reading the summary once', async () => {
        const { api, open } = fakeApi(opened(), opened());
        (api.summary as ReturnType<typeof vi.fn>).mockRejectedValueOnce(gone()).mockResolvedValueOnce(summary());
        const session = new ShareSession(api, 'token');
        await session.start();
        const pass = session.pass();

        const [first, second] = await Promise.all([session.renewed(pass), session.renewed(pass)]);

        expect([first, second]).toEqual([true, true]);
        expect(session.pass()).not.toBe(pass);
        expect(open).toHaveBeenCalledTimes(2);
        expect(api.summary).toHaveBeenCalledTimes(2);
        expect(await session.renewed(pass)).toBe(true);
        expect(api.summary).toHaveBeenCalledTimes(2);
    });

    it('tells a file the browser can not show that the pass works, and checks no more for a while', async () => {
        const { api, open } = fakeApi(opened());
        (api.summary as ReturnType<typeof vi.fn>).mockResolvedValue(summary());
        const session = new ShareSession(api, 'token');
        await session.start();

        expect(await session.renewed(session.pass())).toBe(false);
        expect(await session.renewed(session.pass())).toBe(false);

        expect(api.summary).toHaveBeenCalledTimes(1);
        expect(open).toHaveBeenCalledTimes(1);
    });
});
