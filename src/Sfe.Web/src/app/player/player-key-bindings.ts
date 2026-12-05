import { KeyRegistry } from '../keys/key-binding';

/** The keys of the video player (`runPlayerKey`); the players take none with Ctrl, ⌘ or Alt. */
export const PLAYER_KEYS = {
    playPause: { keys: [' ', 'k'], mod: false, alt: false },
    back: { keys: ['j'], mod: false, alt: false },
    forward: { keys: ['l'], mod: false, alt: false },
    mute: { keys: ['m'], mod: false, alt: false },
    loop: { keys: ['r'], mod: false, alt: false },
    fullscreen: { keys: ['f'], mod: false, alt: false },
    saveFrame: { keys: ['s'], mod: false, alt: false },
    cinema: { keys: ['c'], mod: false, alt: false },
    /** Closes the list of speeds while it is open. */
    closeSpeeds: { keys: ['escape'], mod: false, alt: false },
} as const satisfies KeyRegistry;

/** The audio player's keys: those of the video player that need no picture. */
export const AUDIO_KEYS = {
    playPause: PLAYER_KEYS.playPause,
    back: PLAYER_KEYS.back,
    forward: PLAYER_KEYS.forward,
    mute: PLAYER_KEYS.mute,
    loop: PLAYER_KEYS.loop,
    closeSpeeds: PLAYER_KEYS.closeSpeeds,
} as const satisfies KeyRegistry;
