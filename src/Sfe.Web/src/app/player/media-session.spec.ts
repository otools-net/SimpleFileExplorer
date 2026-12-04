import { MediaSessionHost, MediaSessionLink } from './media-session';

/** A browser's `navigator.mediaSession`, as far as the link uses it. */
class FakeSession {
    metadata: { title: string } | null = null;
    playbackState = 'none';
    readonly handlers = new Map<string, ((details: MediaSessionActionDetails) => void) | null>();
    positions: MediaPositionState[] = [];

    setActionHandler(action: string, handler: ((details: MediaSessionActionDetails) => void) | null): void {
        if (action === 'seekto' && this.refuseSeekTo) throw new TypeError('not supported');
        this.handlers.set(action, handler);
    }

    setPositionState(state: MediaPositionState): void {
        this.positions.push(state);
    }

    refuseSeekTo = false;

    run(action: string, details: Partial<MediaSessionActionDetails> = {}): void {
        this.handlers.get(action)!({ action: action as MediaSessionAction, ...details });
    }
}

describe('MediaSessionLink', () => {
    let session: FakeSession;
    let host: {
        title: ReturnType<typeof vi.fn<() => string>>;
        play: ReturnType<typeof vi.fn<() => void>>;
        pause: ReturnType<typeof vi.fn<() => void>>;
        seekBy: ReturnType<typeof vi.fn<(seconds: number) => void>>;
        seekTo: ReturnType<typeof vi.fn<(seconds: number) => void>>;
        skip: ReturnType<typeof vi.fn<(step: -1 | 1) => void>>;
    };

    beforeEach(() => {
        session = new FakeSession();
        Object.defineProperty(navigator, 'mediaSession', { value: session, configurable: true });
        vi.stubGlobal(
            'MediaMetadata',
            class {
                constructor(readonly init: { title: string }) {
                    Object.assign(this, init);
                }
            },
        );
        host = {
            title: vi.fn(() => 'song.mp3'),
            play: vi.fn<() => void>(),
            pause: vi.fn<() => void>(),
            seekBy: vi.fn<(seconds: number) => void>(),
            seekTo: vi.fn<(seconds: number) => void>(),
            skip: vi.fn<(step: -1 | 1) => void>(),
        };
    });

    afterEach(() => {
        delete (navigator as { mediaSession?: unknown }).mediaSession;
        vi.unstubAllGlobals();
    });

    it("gives the system's controls to the player playing: its name, play, pause, seeks and skips", () => {
        const link = new MediaSessionLink(host, () => 10);
        link.take();

        expect(session.metadata!.title).toBe('song.mp3');
        expect(session.playbackState).toBe('playing');
        session.run('pause');
        session.run('play');
        session.run('seekbackward');
        session.run('seekforward', { seekOffset: 5 });
        session.run('seekto', { seekTime: 42 });
        session.run('nexttrack');
        session.run('previoustrack');

        expect(host.pause).toHaveBeenCalled();
        expect(host.play).toHaveBeenCalled();
        expect(host.seekBy.mock.calls).toEqual([[-10], [5]]);
        expect(host.seekTo).toHaveBeenCalledWith(42);
        expect(host.skip.mock.calls).toEqual([[1], [-1]]);
    });

    it('follows the position and the play state, and lets everything go when released', () => {
        const link = new MediaSessionLink(host, () => 10);
        link.position(95, 30, 1);
        expect(session.positions).toEqual([]); // not taken yet

        link.take();
        link.position(95, 30, 1.5);
        link.position(Number.NaN, 0, 1); // the length not known yet
        link.playing(false);
        expect(session.positions).toEqual([{ duration: 95, position: 30, playbackRate: 1.5 }]);
        expect(session.playbackState).toBe('paused');

        link.release();
        expect(session.metadata).toBeNull();
        expect(session.playbackState).toBe('none');
        expect([...session.handlers.values()].every((handler) => handler === null)).toBe(true);
    });

    it('offers no skips without somewhere to skip to, and skips an action the browser refuses', () => {
        session.refuseSeekTo = true;
        const alone: MediaSessionHost = { ...host, skip: undefined };
        new MediaSessionLink(alone, () => 10).take();

        expect(session.handlers.has('nexttrack')).toBe(false);
        expect(session.handlers.has('seekto')).toBe(false);
        expect(session.handlers.has('play')).toBe(true);
    });

    it('does nothing in a browser without it', () => {
        delete (navigator as { mediaSession?: unknown }).mediaSession;
        const link = new MediaSessionLink(host, () => 10);

        expect(() => {
            link.take();
            link.playing(true);
            link.position(1, 0, 1);
            link.release();
        }).not.toThrow();
    });
});
