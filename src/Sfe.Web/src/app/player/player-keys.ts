import { isTextField } from '../menus/browser-menu';
import { isKeyOf } from '../keys/key-binding';
import { PLAYER_KEYS } from './player-key-bindings';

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
 * Runs the player's shortcut for `key` (lower case; `PLAYER_KEYS`): Space or K play/pause, J/L back/forward, F
 * fullscreen, M mute, S save the frame, R loop, C cinema, Esc closes the speed list. Returns false when the key isn't
 * one of them.
 */
export function runPlayerKey(key: string, actions: PlayerKeyActions): boolean {
    if (isKeyOf(key, PLAYER_KEYS.closeSpeeds)) {
        if (!actions.speedMenuOpen()) return false;
        actions.closeSpeedMenu();
    } else if (isKeyOf(key, PLAYER_KEYS.playPause)) actions.togglePlay();
    else if (isKeyOf(key, PLAYER_KEYS.back)) actions.stepSeek(-1);
    else if (isKeyOf(key, PLAYER_KEYS.forward)) actions.stepSeek(1);
    else if (isKeyOf(key, PLAYER_KEYS.mute)) actions.toggleMute();
    else if (isKeyOf(key, PLAYER_KEYS.loop)) actions.toggleLoop();
    else return runPictureKey(key, actions);
    return true;
}

/** The keys of a player with a picture: F, S and C. */
function runPictureKey(key: string, actions: PlayerKeyActions): boolean {
    if (isKeyOf(key, PLAYER_KEYS.fullscreen) && actions.toggleFullscreen) actions.toggleFullscreen();
    else if (isKeyOf(key, PLAYER_KEYS.saveFrame) && actions.saveFrame) actions.saveFrame();
    else if (isKeyOf(key, PLAYER_KEYS.cinema) && actions.cinemaOffered?.() && actions.toggleCinema)
        actions.toggleCinema();
    else return false;
    return true;
}

/** The key is typed into a field (a marker's name), not meant for the player. */
export function typingIn(event: KeyboardEvent): boolean {
    return event.target instanceof Element && isTextField(event.target);
}
