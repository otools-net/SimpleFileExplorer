/**
 * Keeps the screen on while the slideshow plays (the Screen Wake Lock API). The browser releases the lock when the tab
 * is hidden: it is asked again when the tab shows again, if it is still wanted. Browsers without the API, or that
 * refuse it (no secure context, low battery), leave the screen to its usual timeout.
 */
export class ScreenWakeLock {
    private sentinel: WakeLockSentinel | null = null;
    private wanted = false;
    private readonly onVisibility = (): void => {
        if (this.wanted && document.visibilityState === 'visible') void this.request();
    };

    constructor() {
        document.addEventListener('visibilitychange', this.onVisibility);
    }

    /** Keeps the screen on, from now until `release`. */
    hold(): void {
        this.wanted = true;
        void this.request();
    }

    /** Lets the screen turn off again. */
    release(): void {
        this.wanted = false;
        const sentinel = this.sentinel;
        this.sentinel = null;
        sentinel?.release().catch(() => {});
    }

    destroy(): void {
        this.release();
        document.removeEventListener('visibilitychange', this.onVisibility);
    }

    private async request(): Promise<void> {
        if (this.sentinel || !('wakeLock' in navigator)) return;
        try {
            const sentinel = await navigator.wakeLock.request('screen');
            // Released (paused, stopped) while it was being granted.
            if (!this.wanted || this.sentinel) {
                await sentinel.release();
                return;
            }
            this.sentinel = sentinel;
            // The browser releases it by itself when the tab is hidden.
            sentinel.addEventListener('release', () => {
                if (this.sentinel === sentinel) this.sentinel = null;
            });
        } catch {
            // Refused: the screen keeps its usual timeout.
        }
    }
}
