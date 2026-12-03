import { MenuEntry } from '../menus/context-menu';
import { PlayerTexts, playerTexts } from './player-texts';

/** The rates the speed button offers. */
export const SPEEDS = [0.5, 0.75, 1, 1.25, 1.5, 2];

/** Back (-1) or forward (1) by `seekStep` seconds. */
export function seekEntry(direction: -1 | 1, seekStep: number, run: () => void, texts = playerTexts): MenuEntry {
    return direction < 0
        ? {
              id: 'back',
              label: texts.back(seekStep),
              icon: 'rewind',
              shortcut: 'J',
              title: texts.backHint(seekStep),
              run,
          }
        : {
              id: 'forward',
              label: texts.forward(seekStep),
              icon: 'forward',
              shortcut: 'L',
              title: texts.forwardHint(seekStep),
              run,
          };
}

/**
 * Speed › the rates, the one playing (`speed`, read when the rates show) checked; `setSpeed` plays at the one
 * picked.
 */
export function speedEntry(
    speed: () => number,
    setSpeed: (rate: number) => void,
    texts: PlayerTexts = playerTexts,
): MenuEntry {
    return {
        id: 'speed',
        label: texts.speed(speed()),
        icon: 'fast',
        title: texts.speedHint(),
        submenu: () =>
            SPEEDS.map((rate) => ({
                id: `speed-${rate}`,
                label: texts.rate(rate),
                icon: rate === speed() ? 'check' : 'fast',
                title: texts.rateHint(rate),
                run: () => setSpeed(rate),
            })),
    };
}

/** Convert: the server's conversion played instead of the file. */
export function convertEntry(run: () => void): MenuEntry {
    const texts = playerTexts;
    return { id: 'convert', label: texts.convert(), icon: 'refresh', title: texts.convertHint(), run };
}

/**
 * Loop: in the "⋯" menu (`checked`) an on/off entry with a check mark; in the context menu, its label says what it
 * does.
 */
export function loopEntry(looping: boolean, checked: boolean, run: () => void, texts = playerTexts): MenuEntry {
    return {
        id: 'loop',
        label: texts.loop(checked ? false : looping),
        icon: 'loop',
        shortcut: 'R',
        title: texts.loopHint(looping),
        ...(checked ? { checked: looping } : {}),
        run,
    };
}

/** Save this frame. */
export function saveFrameEntry(run: () => void): MenuEntry {
    const texts = playerTexts;
    return {
        id: 'saveFrame',
        label: texts.saveFrame(),
        icon: 'camera',
        shortcut: 'S',
        title: texts.saveFrameHint(),
        run,
    };
}

/** Cinema mode, on or off (a check mark). */
export function cinemaEntry(cinema: boolean, run: () => void): MenuEntry {
    const texts = playerTexts;
    return {
        id: 'cinema',
        label: texts.cinema(false),
        icon: 'cinema',
        shortcut: 'C',
        title: texts.cinemaHint(cinema),
        checked: cinema,
        run,
    };
}

/** What the player's controls are, for its part of a context menu. */
export interface PlayerMenuState {
    paused: boolean;
    speed: () => number;
    looping: boolean;
    muted: boolean;
    fullscreen: boolean;
}

/** What the entries of the player's part of a context menu run. */
export interface PlayerMenuActions {
    togglePlay(): void;
    setSpeed(rate: number): void;
    toggleLoop(): void;
    toggleMute(): void;
    saveFrame(): void;
    toggleFullscreen(): void;
    togglePictureInPicture(): void;
}

/**
 * The player's part of a context menu (a right click on the video): its controls, as entries, with their keys; picture
 * in picture where the browser has it.
 */
export function playerMenuEntries(state: PlayerMenuState, actions: PlayerMenuActions): MenuEntry[] {
    const texts = playerTexts;
    const { paused, muted, fullscreen } = state;
    const entries: MenuEntry[] = [
        {
            id: 'play',
            label: texts.play(paused),
            icon: paused ? 'play' : 'pause',
            shortcut: 'K',
            title: texts.playHint(paused),
            run: () => actions.togglePlay(),
        },
        speedEntry(state.speed, (rate) => actions.setSpeed(rate)),
        loopEntry(state.looping, false, () => actions.toggleLoop()),
        {
            id: 'mute',
            label: texts.mute(muted),
            icon: muted ? 'volume' : 'muted',
            shortcut: 'M',
            title: texts.muteHint(muted),
            run: () => actions.toggleMute(),
        },
        saveFrameEntry(() => actions.saveFrame()),
        {
            id: 'fullscreen',
            label: texts.fullScreen(fullscreen),
            icon: fullscreen ? 'exit-fullscreen' : 'fullscreen',
            shortcut: 'F',
            title: texts.fullScreenHint(fullscreen),
            run: () => actions.toggleFullscreen(),
        },
    ];
    if (typeof document !== 'undefined' && document.pictureInPictureEnabled)
        entries.push({
            id: 'pictureInPicture',
            label: texts.pictureInPicture(),
            icon: 'window',
            title: texts.pictureInPictureHint(),
            run: () => actions.togglePictureInPicture(),
        });
    return entries;
}
