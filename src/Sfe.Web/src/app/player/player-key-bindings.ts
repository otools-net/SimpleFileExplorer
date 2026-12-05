import { KeyRegistry } from '../keys/key-binding';

/** The keys of the video player (`runPlayerKey`); the players take none with Ctrl, ⌘ or Alt. */
export const PLAYER_KEYS = {
    playPause: { keys: [' ', 'k'] },
    back: { keys: ['j'] },
    forward: { keys: ['l'] },
    mute: { keys: ['m'] },
    loop: { keys: ['r'] },
    fullscreen: { keys: ['f'] },
    saveFrame: { keys: ['s'] },
    cinema: { keys: ['c'] },
    /** Closes the list of speeds while it is open. */
    closeSpeeds: { keys: ['escape'] },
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
