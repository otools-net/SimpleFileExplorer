import { LandscapeLock } from './landscape-lock';

/**
 * Fullscreen and picture in picture for a player: the player element in fullscreen (on the iPhone, only the video
 * element can be), the screen turned sideways for a wide video on a phone (`LandscapeLock`).
 */
export class PlayerFullscreen {
    private readonly landscape: LandscapeLock;

    constructor(
        private readonly player: HTMLElement,
        private readonly video: () => HTMLVideoElement,
    ) {
        this.landscape = new LandscapeLock(player, video);
    }

    /** The player is the element in fullscreen. */
    isOn(): boolean {
        return document.fullscreenElement === this.player;
    }

    async toggle(): Promise<void> {
        const video = this.video() as HTMLVideoElement & { webkitEnterFullscreen?: () => void };
        try {
            if (document.fullscreenElement) await document.exitFullscreen();
            else if (this.player.requestFullscreen) {
                await this.player.requestFullscreen({ navigationUI: 'hide' });
                this.landscape.turn();
            } else video.webkitEnterFullscreen?.(); // iPhone: only the video element itself can go fullscreen
        } catch {
            // Refused (e.g. not triggered by a user gesture): stay as is.
        }
    }

    /** Fullscreen began or ended: the screen is free again when it ended. */
    changed(): void {
        if (!document.fullscreenElement) this.landscape.release();
    }

    /** The video loaded again (a conversion from elsewhere) or its size is known: sideways again if it must be. */
    videoLoaded(): void {
        this.landscape.turn();
    }

    async togglePictureInPicture(): Promise<void> {
        try {
            if (document.pictureInPictureElement) await document.exitPictureInPicture();
            else await this.video().requestPictureInPicture();
        } catch {
            // Refused (no video yet, or not allowed here): stay as is.
        }
    }

    /** The player goes: out of fullscreen, the screen free. */
    destroy(): void {
        if (this.isOn()) document.exitFullscreen().catch(() => {});
        this.landscape.release();
    }
}
