import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, output } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { formatDuration, joinParts } from '../../core/format';
import { Rights } from '../../core/rights';
import { IconComponent } from '../../shared/icon.component';
import { miniTexts } from './mini-player-texts';
import { PlayQueue } from './play-queue';
import { QueueTrack } from './queue-tracks';

/**
 * The tracks of the queue, above the mini player (a sheet on phones): the track playing marked, a click plays another
 * one, and each can move up or down or leave. Shuffle, repeat and Close the player are here too, since a phone's bar
 * has no room for them. Titles and artists come from the files' tags when the index has read them.
 */
@Component({
    selector: 'sfe-queue-sheet',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'queue-sheet-host' },
    templateUrl: './queue-sheet.component.html',
})
export class QueueSheetComponent {
    protected readonly queue = inject(PlayQueue);
    protected readonly texts = miniTexts;
    readonly closed = output<void>();
    /** Save the queue as a playlist… (the mini player holds the dialog). */
    readonly savePlaylist = output<void>();
    /** The session may upload files somewhere: a playlist is saved as an upload. */
    protected readonly canSave = inject(ConfigService).can(Rights.uploadFiles);

    constructor() {
        const host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
        afterNextRender(() => host.querySelector('.queue-track.current')?.scrollIntoView({ block: 'nearest' }));
    }

    protected title(track: QueueTrack): string {
        return track.item.music?.title || track.item.name;
    }

    protected byline(track: QueueTrack): string {
        const music = track.item.music;
        return joinParts([music?.artist ?? music?.albumArtist, music?.album], ' — ');
    }

    protected length(track: QueueTrack): string {
        const seconds = track.item.duration;
        return seconds ? formatDuration(seconds) : '';
    }

    protected clear(): void {
        this.closed.emit();
        this.queue.clear();
    }
}
