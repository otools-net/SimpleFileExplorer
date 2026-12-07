import { signal } from '@angular/core';
import { SPEEDS } from './player-menus';

/** What the speed button of a player needs from it. */
export interface PlayerSpeedHost {
    video(): HTMLMediaElement;
    /** The player, whose height bounds the list of rates. */
    player: HTMLElement;
    showControls(): void;
}

/**
 * The speed button of a video player and its list of rates (`SPEEDS`): the rate chosen, whether the list is open, and
 * the room the list has.
 */
export class PlayerSpeed {
    /** The rate chosen (a held finger plays faster for a while without changing it). */
    readonly rate = signal(1);
    readonly menuOpen = signal(false);
    readonly rates = SPEEDS;
    /** Room above the button, which the player clips: short players get the rates in two rows, then a scroll bar. */
    menuHeight = 0;

    constructor(private readonly host: PlayerSpeedHost) {}

    toggleMenu(): void {
        this.menuHeight = Math.max(80, this.host.player.clientHeight - 64);
        this.menuOpen.update((open) => !open);
        this.host.showControls();
    }

    set(rate: number): void {
        this.host.video().playbackRate = rate;
        this.rate.set(rate);
        this.menuOpen.set(false);
        this.host.showControls();
    }

    /** A press anywhere but on the list or its button closes it. */
    closeOutside(event: Event): void {
        if (this.menuOpen() && !(event.target as Element).closest?.('.player-speed-wrap')) this.menuOpen.set(false);
    }
}
