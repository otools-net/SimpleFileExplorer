import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    inject,
    input,
    signal,
    untracked,
    ViewEncapsulation,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { formatDuration, joinParts } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { Dialogs } from '../../library/dialogs.service';
import { isPlayable } from '../../player/mini/playable';
import { MiniPlayerShell } from '../../player/mini/mini-player-shell';
import { IconComponent } from '../../shared/icon.component';
import { FILE_VIEW_HOST, FileFormat } from '../formats';
import { PlaylistEntry, PlaylistView } from './playlist.models';
import { playlistTexts as texts } from './playlist-texts';

/**
 * A playlist file (agents/docs/features/playlists.md): its entries in their order, those that point to an audio file
 * of the library ready to play in the music player (all of them, or from one), the others greyed out with their text:
 * a file that isn't there (or that the session may not open), a web address (never followed).
 */
@Component({
    selector: 'sfe-playlist-view',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/playlist-view.css',
    host: { class: 'playlist-view' },
    templateUrl: './playlist-view.component.html',
})
export class PlaylistViewComponent {
    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    readonly edit = input(false);

    private readonly api = inject(Api);
    private readonly shell = inject(MiniPlayerShell);
    private readonly dialogs = inject(Dialogs);
    private readonly host = inject(FILE_VIEW_HOST, { optional: true });

    protected readonly texts = texts;
    protected readonly playlist = signal<PlaylistView | null>(null);
    protected readonly failed = signal(false);
    /** The audio files the music player can play, in the playlist's order. */
    protected readonly playable = computed(() =>
        (this.playlist()?.entries ?? []).flatMap((entry) => (playable(entry) ? [entry.item] : [])),
    );
    protected readonly summary = computed(() => {
        const entries = this.playlist()?.entries ?? [];
        return texts.summary(entries.length, entries.length - this.playable().length);
    });

    constructor() {
        let request: AbortController | null = null;
        effect(() => {
            const path = this.item().path;
            untracked(() => {
                request?.abort();
                request = new AbortController();
                void this.load(path, request.signal);
            });
        });
        inject(DestroyRef).onDestroy(() => request?.abort());
    }

    protected canPlay(entry: PlaylistEntry): boolean {
        return playable(entry);
    }

    protected title(entry: PlaylistEntry): string {
        const music = entry.item?.music;
        return music?.title || entry.title || entry.item?.name || entry.text;
    }

    protected byline(entry: PlaylistEntry): string {
        if (entry.state === 'web') return texts.web();
        if (entry.state === 'missing') return texts.missing(entry.text);
        if (!entry.item || !isPlayable(entry.item)) return texts.notAudio();
        const music = entry.item.music;
        return joinParts([music?.artist ?? music?.albumArtist, music?.album], ' — ');
    }

    protected length(entry: PlaylistEntry): string {
        const seconds = entry.item?.duration || entry.duration;
        return seconds && seconds > 0 ? formatDuration(seconds) : '';
    }

    /** Plays the playlist, from `from` when given; the viewer makes way for the music player. */
    protected play(from?: LibraryItem): void {
        const files = this.playable();
        if (!files.length) return;
        this.shell.run((queue) => queue.playItems(files, from));
        if (this.host?.place !== 'page') this.dialogs.viewer()?.close();
    }

    protected add(): void {
        const files = this.playable();
        if (files.length) this.shell.run((queue) => queue.add(files));
    }

    private async load(path: string, signal: AbortSignal): Promise<void> {
        this.playlist.set(null);
        this.failed.set(false);
        try {
            this.playlist.set(await this.api.playlist(path, signal));
        } catch {
            if (!signal.aborted) this.failed.set(true);
        }
    }
}

function playable(entry: PlaylistEntry): entry is PlaylistEntry & { item: LibraryItem } {
    return entry.state === 'found' && entry.item !== null && isPlayable(entry.item);
}
