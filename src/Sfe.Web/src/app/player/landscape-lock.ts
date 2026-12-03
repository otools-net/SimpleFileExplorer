/** `ScreenOrientation.lock`, missing from some DOM typings and from browsers without it. */
type LockableOrientation = ScreenOrientation & { lock?(orientation: 'landscape' | 'portrait'): Promise<void> };

/**
 * On a phone or tablet, a wide video turns the screen sideways while in fullscreen, as YouTube does. Browsers only
 * lock the orientation of a page in fullscreen (Android); elsewhere `lock` is missing or refuses, harmlessly. The
 * iPhone's own video fullscreen turns by itself. The lock is held until fullscreen ends: Chrome's own handling of
 * the video lets the screen turn back when it loads again (a seek asking the conversion from elsewhere), so it is
 * locked again then (`turn` once more) and whenever the screen turns upright.
 */
export class LandscapeLock {
    /** The screen is held sideways for a fullscreen video, to free when it ends. */
    private locked = false;

    /** `player` is the element in fullscreen, `video` the one whose size says whether it is wide. */
    constructor(
        private readonly player: HTMLElement,
        private readonly video: () => HTMLVideoElement,
    ) {}

    /** Turns the screen sideways when the player is in fullscreen on a touch screen and its video is wide. */
    turn(): void {
        const orientation = screen.orientation as LockableOrientation | undefined;
        if (
            !orientation?.lock ||
            document.fullscreenElement !== this.player ||
            !matchMedia('(pointer: coarse)').matches ||
            !this.isWide()
        )
            return;
        if (!this.locked) {
            this.locked = true;
            orientation.addEventListener?.('change', this.keepLandscape);
        }
        orientation.lock('landscape').catch(() => {});
    }

    /** Lets the screen turn freely again (fullscreen ended, the player closed). */
    release(): void {
        if (!this.locked) return;
        this.locked = false;
        screen.orientation?.removeEventListener?.('change', this.keepLandscape);
        try {
            screen.orientation?.unlock();
        } catch {
            // Already free.
        }
    }

    /** Locks it sideways again when something else let it turn back (a seek reloading the video, the browser). */
    private readonly keepLandscape = () => {
        if (screen.orientation?.type?.startsWith('portrait')) this.turn();
    };

    private isWide(): boolean {
        const video = this.video();
        return video.videoWidth > video.videoHeight;
    }
}
