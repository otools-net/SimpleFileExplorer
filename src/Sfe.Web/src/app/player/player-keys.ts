/** What the player's keys do. */
export interface PlayerKeyActions {
    speedMenuOpen(): boolean;
    closeSpeedMenu(): void;
    togglePlay(): void;
    stepSeek(direction: -1 | 1): void;
    toggleMute(): void;
    toggleLoop(): void;
    /** A player without a picture (audio) has no full screen, no frame to save and no cinema mode: F, S, C are free. */
    toggleFullscreen?(): void;
    saveFrame?(): void;
    /** Cinema mode is offered (C does nothing elsewhere). */
    cinemaOffered?(): boolean;
    toggleCinema?(): void;
}

/**
 * Runs the player's shortcut for `key` (lower case): Space or K play/pause, J/L back/forward, F fullscreen, M mute,
 * S save the frame, R loop, C cinema, Esc closes the speed list. Returns false when the key isn't one of them.
 */
export function runPlayerKey(key: string, actions: PlayerKeyActions): boolean {
    switch (key) {
        case 'escape':
            if (!actions.speedMenuOpen()) return false;
            actions.closeSpeedMenu();
            return true;
        case ' ':
        case 'k':
            actions.togglePlay();
            return true;
        case 'j':
        case 'l':
            actions.stepSeek(key === 'j' ? -1 : 1);
            return true;
        case 'f':
            if (!actions.toggleFullscreen) return false;
            actions.toggleFullscreen();
            return true;
        case 'm':
            actions.toggleMute();
            return true;
        case 's':
            if (!actions.saveFrame) return false;
            actions.saveFrame();
            return true;
        case 'r':
            actions.toggleLoop();
            return true;
        case 'c':
            if (!actions.cinemaOffered?.() || !actions.toggleCinema) return false;
            actions.toggleCinema();
            return true;
        default:
            return false;
    }
}
