/** What the system's media controls (lock screen, headset buttons, media keys) ask of the player playing. */
export interface MediaSessionHost {
    /** The name shown by the system: the title that the file's tags give, or the file's name. */
    title(): string;
    /** The artist and the album that the file's tags give, when they do. */
    artist?(): string;
    album?(): string;
    play(): void;
    pause(): void;
    /** Jumps by `seconds` (negative: back). */
    seekBy(seconds: number): void;
    seekTo(seconds: number): void;
    /** The previous (-1) or the next (1) file; absent where there is none to go to (an archive's entry). */
    skip?(step: -1 | 1): void;
}

type Handler = [MediaSessionAction, MediaSessionActionHandler];

/**
 * The browser's Media Session (`navigator.mediaSession`): the phone's lock screen, a headset's buttons and the
 * keyboard's media keys drive the player that has it, and show its file's name. Nothing leaves the browser. Taken by
 * the player that starts playing, given back when it is destroyed. Browsers without it (or without an action) skip it.
 */
export class MediaSessionLink {
    private owned = false;

    constructor(
        private readonly host: MediaSessionHost,
        private readonly seekStep: () => number,
    ) {}

    /** The player started playing: the system's controls are its own now. */
    take(): void {
        const session = mediaSession();
        if (!session) return;
        this.owned = true;
        if (typeof MediaMetadata !== 'undefined') session.metadata = new MediaMetadata(this.metadata());
        for (const [action, handler] of this.handlers()) setHandler(session, action, handler);
        session.playbackState = 'playing';
    }

    /** Playing or paused, as the system shows it. */
    playing(playing: boolean): void {
        const session = mediaSession();
        if (session && this.owned) session.playbackState = playing ? 'playing' : 'paused';
    }

    /** Where it is, so that the system's position bar follows. */
    position(duration: number, position: number, playbackRate: number): void {
        const session = mediaSession();
        if (!session || !this.owned || !Number.isFinite(duration) || duration <= 0) return;
        try {
            session.setPositionState?.({ duration, position: Math.min(position, duration), playbackRate });
        } catch {
            // An older browser refusing a value: the system shows no position, nothing else changes.
        }
    }

    /** The player is going away: the system's controls are let go. */
    release(): void {
        const session = mediaSession();
        if (!session || !this.owned) return;
        this.owned = false;
        for (const [action] of this.handlers()) setHandler(session, action, null);
        session.metadata = null;
        session.playbackState = 'none';
    }

    private metadata(): MediaMetadataInit {
        const host = this.host;
        return { title: host.title(), artist: host.artist?.() ?? '', album: host.album?.() ?? '' };
    }

    private handlers(): Handler[] {
        const host = this.host;
        const handlers: Handler[] = [
            ['play', () => host.play()],
            ['pause', () => host.pause()],
            ['seekbackward', (details) => host.seekBy(-(details.seekOffset ?? this.seekStep()))],
            ['seekforward', (details) => host.seekBy(details.seekOffset ?? this.seekStep())],
            ['seekto', (details) => details.seekTime !== undefined && host.seekTo(details.seekTime)],
        ];
        if (host.skip) {
            const skip = host.skip.bind(host);
            handlers.push(['previoustrack', () => skip(-1)], ['nexttrack', () => skip(1)]);
        }
        return handlers;
    }
}

function mediaSession(): MediaSession | null {
    return typeof navigator !== 'undefined' && 'mediaSession' in navigator ? navigator.mediaSession : null;
}

/** A browser that doesn't know an action throws: that action is left out. */
function setHandler(
    session: MediaSession,
    action: MediaSessionAction,
    handler: MediaSessionActionHandler | null,
): void {
    try {
        session.setActionHandler(action, handler);
    } catch {
        // Not supported here.
    }
}
