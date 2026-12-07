import { inject } from '@angular/core';
import { LibraryItem } from '../../core/models/models';
import { Dialogs } from '../../library/dialogs.service';
import { MenuEntry } from '../../menus/context-menu';
import { MiniPlayerShell } from './mini-player-shell';

/** The viewer's "Keep playing while you browse" texts. */
export const handOverTexts = {
    label: () => $localize`Keep playing while you browse`,
    hint: () =>
        $localize`Close the viewer and go on playing this file and the next ones of the folder in the music player.`,
};

/**
 * The audio player of the viewer gives its file to the mini player (mini-player.md): the queue becomes the audio files
 * of the listing from this one, it goes on from where it is, and the viewer closes. Made in the player's injection
 * context.
 */
export class HandOver {
    private readonly shell = inject(MiniPlayerShell);
    private readonly dialogs = inject(Dialogs);

    constructor(private readonly position: () => number) {}

    entry(item: LibraryItem | null): MenuEntry {
        return {
            id: 'keepPlaying',
            label: handOverTexts.label(),
            icon: 'audio',
            title: handOverTexts.hint(),
            disabled: !item,
            run: () => this.run(item),
        };
    }

    run(item: LibraryItem | null): void {
        if (!item) return;
        const at = this.position();
        this.dialogs.viewer()?.close();
        this.shell.run((queue) => queue.playListed(item, at));
    }
}
