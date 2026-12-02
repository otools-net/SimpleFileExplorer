import { signal } from '@angular/core';

const HIDE_CONTROLS_MS = 2500;

/** What the visibility of a player's controls asks it. */
export interface ControlsVisibilityHost {
    /** The video is paused (the controls stay then). */
    paused(): boolean;
    /** The speed list is open (the controls stay then). */
    menuOpen(): boolean;
}

/** A player's controls: shown on a move or a press, hidden a moment later while the video plays. */
export class ControlsVisibility {
    readonly visible = signal(true);

    private hideTimer = 0;

    constructor(private readonly host: ControlsVisibilityHost) {}

    show(): void {
        this.visible.set(true);
        this.scheduleHide();
    }

    /** Hidden a moment from now if the video plays. */
    scheduleHide(): void {
        clearTimeout(this.hideTimer);
        if (!this.host.paused()) this.hideTimer = setTimeout(() => this.hide(), HIDE_CONTROLS_MS);
    }

    /** A tap: hidden at once while the video plays, else shown. */
    toggle(): void {
        if (this.visible() && !this.host.paused()) {
            clearTimeout(this.hideTimer);
            this.visible.set(false);
        } else {
            this.show();
        }
    }

    destroy(): void {
        clearTimeout(this.hideTimer);
    }

    private hide(): void {
        if (!this.host.paused() && !this.host.menuOpen()) this.visible.set(false);
    }
}
