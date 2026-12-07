import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    ElementRef,
    inject,
    signal,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { AudioPlayerComponent } from '../audio-player.component';
import { AudioSound } from '../audio-sound';
import { miniTexts } from './mini-player-texts';
import { MiniKeyActions, runMiniKey } from './mini-player-keys';
import { PlayQueue, TrackStart } from './play-queue';
import { QueueSheetComponent } from './queue-sheet.component';
import { SavePlaylistDialog } from './save-playlist.dialog';
import { keepClearance, pauseForOtherMedia } from './mini-player-page';

/**
 * The mini player (agents/docs/features/mini-player.md): a bar at the bottom of every page, outside the router outlet,
 * so that the music goes on while the person browses (not across a reload: the queue is kept, paused). It shows the
 * queue's track in the app's audio player (`sfe-audio-player`, with its Media Session link), one player per track,
 * and the queue's own buttons; the queue opens above it (a sheet on phones). Its chunk loads when something is
 * queued (`MiniPlayerShell`).
 */
@Component({
    selector: 'sfe-mini-player',
    imports: [AudioPlayerComponent, IconComponent, QueueSheetComponent, SavePlaylistDialog],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/mini-player.css',
    host: {
        class: 'mini-player',
        role: 'region',
        '[attr.aria-label]': 'texts.player()',
        '[hidden]': '!shown()',
        '(document:keydown)': 'onKeydown($event)',
    },
    templateUrl: './mini-player.component.html',
})
export class MiniPlayerComponent {
    protected readonly queue = inject(PlayQueue);
    protected readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    private readonly player = viewChild<AudioPlayerComponent>('player');

    protected readonly texts = miniTexts;
    /** The track shown, as a list of one: a new player for each track started (`@for` by its serial). */
    protected readonly starts = computed(() => {
        const start = this.queue.start();
        return start ? [start] : [];
    });
    /** Signed in (the page of a share link and the sign-in page show no player). */
    protected readonly shown = computed(() => Boolean(this.config.config()) && this.starts().length > 0);
    protected readonly sheetOpen = signal(false);
    /** The volume, mute and speed, from one track to the next. */
    protected readonly sound: AudioSound = { volume: 1, muted: false, rate: 1 };
    /** Tracks that couldn't be played one after another: the queue stops when none of them can. */
    private failures = 0;

    private readonly keys: MiniKeyActions = {
        togglePlay: () => this.player()?.togglePlay(),
        step: (by) => void this.queue.step(by),
        toggleQueue: () => this.sheetOpen.update((open) => !open),
        closeQueue: () => {
            const open = this.sheetOpen();
            this.sheetOpen.set(false);
            return open;
        },
    };

    constructor() {
        this.queue.follow(() => this.player()?.currentTime() ?? 0);
        const destroy = inject(DestroyRef);
        destroy.onDestroy(keepClearance(this.host));
        destroy.onDestroy(pauseForOtherMedia(this.host));
        const keep = () => this.queue.keep();
        window.addEventListener('pagehide', keep);
        destroy.onDestroy(() => window.removeEventListener('pagehide', keep));
    }

    protected onKeydown(event: KeyboardEvent): void {
        const own = this.host.contains(event.target as Node) && this.player()?.handleKey(event);
        if (own || runMiniKey(event, this.keys)) event.preventDefault();
    }

    protected onFinished(): void {
        this.failures = 0;
        void this.queue.step(1, true);
    }

    /** The browser can't play the track: the next one, unless no track of the queue could be played. */
    protected onUnsupported(start: TrackStart): void {
        this.toasts.warning(this.texts.cantPlay(start.track.item.name));
        if (++this.failures < this.queue.tracks().length && start.autoplay) void this.queue.step(1);
    }

    protected close(): void {
        this.sheetOpen.set(false);
        this.queue.clear();
    }
}
