import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { LibraryItem } from '../../core/models/models';
import { ToastService } from '../../core/feedback/toast.service';
import { ListingStore } from '../../library/listing.store';
import { FolderSource, listingSource, nextPage } from './folder-source';
import { isPlayable } from './playable';
import { MiniPlayerShell } from './mini-player-shell';
import { miniTexts as texts } from './mini-player-texts';
import { keptQueue, readKeptQueue, writeKeptQueue } from './queue-storage';
import * as tracks from './queue-tracks';
import { QueueState, QueueTrack } from './queue-tracks';

/** Tracks the queue holds at most: a folder played further than that drops the tracks played long ago. */
export const MAX_TRACKS = 1000;
/** Tracks left after the one playing when the next page of the folder is asked for. */
const AHEAD = 3;
/** Pages of a folder read at most to find its first audio file (a folder of pictures with a song at the end). */
const SEARCH_PAGES = 5;

/** How the player shows the track playing: from where, and whether it starts by itself. */
export interface TrackStart {
    track: QueueTrack;
    /** Seconds; 0: where the account's playback says (resume), or the start. */
    at: number;
    autoplay: boolean;
    /** A number of its own: the same track started again gets a new player. */
    serial: number;
}

/**
 * The queue of the mini player (agents/docs/features/mini-player.md): what plays, in which order, what comes next.
 * Play folder reads the folder's audio files a page at a time as the queue plays, so the queue of a huge folder is a
 * window that moves on (`MAX_TRACKS`). This browser keeps the paths of the queue for the next visit.
 */
@Injectable({ providedIn: 'root' })
export class PlayQueue {
    private readonly api = inject(Api);
    private readonly toasts = inject(ToastService);
    private readonly shell = inject(MiniPlayerShell);
    private readonly store = inject(ListingStore);

    private readonly state = signal<QueueState>(tracks.EMPTY_QUEUE);
    private readonly source = signal<FolderSource | null>(null);
    private loading: Promise<void> | null = null;
    private serial = 0;
    /** Where the player is in the track playing: given by the player, kept with the queue. */
    private position: () => number = () => 0;

    readonly tracks = computed(() => this.state().tracks);
    readonly index = computed(() => this.state().index);
    readonly shuffle = computed(() => this.state().shuffle);
    readonly repeat = computed(() => this.state().repeat);
    /** The folder has more pages to read. */
    readonly more = computed(() => Boolean(this.source() && !this.source()?.done));
    /** The track shown by the player, and how it starts; a new object for each track started. */
    readonly start = signal<TrackStart | null>(null);

    constructor() {
        const kept = readKeptQueue();
        if (!kept) return;
        this.state.set(kept.state);
        this.source.set(kept.source);
        const track = kept.state.tracks[kept.state.index];
        if (track) {
            this.start.set({ track, at: kept.position, autoplay: false, serial: ++this.serial });
            void this.describe(track);
        }
        this.shell.playing.set(Boolean(track));
    }

    /** Where the player is now, for the queue kept (`keep`). */
    follow(position: () => number): void {
        this.position = position;
    }

    /** Plays `items` (audio files among them) from the one at `from`; `source`: the folder they come from. */
    playItems(items: readonly LibraryItem[], from?: LibraryItem, source: FolderSource | null = null, at = 0): void {
        let files = items.filter(isPlayable);
        let start = from ? files.findIndex((file) => file.path === from.path) : 0;
        if (start < 0 && from) [files, start, source] = [[from], 0, null];
        this.source.set(source);
        this.update(tracks.replaced(this.state(), files, start));
        this.play(at);
    }

    /**
     * Plays the audio files of the listing from `item` (the first one without), at `at` seconds, and reads on in the
     * folder as the queue plays: Play folder on the folder listed, or the viewer's file handed over.
     */
    playListed(item: LibraryItem | null, at = 0): void {
        const items = this.store.items();
        if (!items.some(isPlayable)) {
            const path = this.store.route().path;
            if (!item && !this.store.route().q) void this.playFolder(path);
            return;
        }
        this.playItems(items, item ?? undefined, listingSource(this.store), at);
    }

    /** Plays the audio files of the folder `path` in the order of the listing, a page at a time. */
    async playFolder(path: string): Promise<void> {
        const store = this.store;
        const listed = !store.timeline() && !store.searching();
        const [sort, desc] = listed ? [store.sort(), store.descending()] : (['name', false] as const);
        await this.playFolderIn({ path, sort, desc, folderOrder: store.folderOrders() });
    }

    private async playFolderIn(folder: Omit<FolderSource, 'offset' | 'done'>): Promise<void> {
        let source: FolderSource = { ...folder, offset: 0, done: false };
        try {
            for (let page = 0; page < SEARCH_PAGES && !source.done; page++) {
                const read = await nextPage(this.api, source);
                source = read.source;
                if (read.files.length) return this.playItems(read.files, undefined, source);
            }
        } catch {
            this.toasts.error(texts.notLoaded());
            return;
        }
        this.toasts.show(texts.noMusic());
    }

    /** Plays the audio files of the playlist `path` that the session may open, in its order (playlists.md). */
    async playPlaylist(path: string): Promise<void> {
        let files: LibraryItem[];
        try {
            const playlist = await this.api.playlist(path);
            files = playlist.entries.flatMap((entry) => (entry.item && isPlayable(entry.item) ? [entry.item] : []));
        } catch {
            this.toasts.error(texts.playlistNotRead());
            return;
        }
        if (files.length) this.playItems(files);
        else this.toasts.show(texts.playlistEmpty());
    }

    /** `items` added at the end; they start playing when nothing played. */
    add(items: readonly LibraryItem[]): void {
        const files = items.filter(isPlayable);
        if (!files.length) return;
        const idle = this.index() < 0;
        this.update(tracks.appended(this.state(), files));
        if (idle) this.selectIndex(this.state().tracks.length - files.length);
        this.toasts.show(texts.added(files.length));
    }

    /** `items` played right after the track playing. */
    playNext(items: readonly LibraryItem[]): void {
        const files = items.filter(isPlayable);
        if (!files.length) return;
        const idle = this.index() < 0;
        this.update(tracks.insertedNext(this.state(), files));
        if (idle) this.selectIndex(0);
        this.toasts.show(texts.playNext(files.length));
    }

    /** The track `key` plays now. */
    select(key: number): void {
        this.selectIndex(this.state().tracks.findIndex((track) => track.key === key));
    }

    remove(key: number): void {
        const playing = this.state().tracks[this.index()]?.key;
        this.update(tracks.removed(this.state(), key));
        if (playing === key) this.play();
    }

    move(key: number, by: number): void {
        this.update(tracks.moved(this.state(), key, by));
    }

    toggleShuffle(): void {
        this.update(tracks.withShuffle(this.state(), !this.shuffle()));
    }

    cycleRepeat(): void {
        this.update(tracks.withRepeat(this.state(), tracks.nextRepeat(this.repeat())));
    }

    /** The next track (`ended`: the one playing ended), or the previous one; nothing after the last without repeat. */
    async step(by: 1 | -1, ended = false): Promise<void> {
        if (by > 0 && this.index() >= this.tracks().length - 1 && this.more()) await this.loadMore();
        const to = tracks.stepIndex(this.state(), by, ended);
        if (to !== null) this.selectIndex(to);
        else if (ended) this.keep();
    }

    /** Stops the music and empties the queue; the player hides. */
    clear(): void {
        this.state.set({ ...tracks.EMPTY_QUEUE, shuffle: this.shuffle(), repeat: this.repeat() });
        this.source.set(null);
        this.start.set(null);
        this.shell.playing.set(false);
        this.shell.shown.set(false);
        writeKeptQueue(null);
    }

    /** The queue kept by this browser as it is now (also when the page is left). */
    keep(): void {
        const state = this.state();
        writeKeptQueue(state.tracks.length ? keptQueue(state, this.position(), this.source()) : null);
    }

    private selectIndex(index: number): void {
        if (index < 0 || index >= this.tracks().length) return;
        this.update({ ...this.state(), index });
        this.play();
    }

    /** The track at the index plays (from `at` seconds), and the folder's next page comes when few are left. */
    private play(at = 0): void {
        const track = this.state().tracks[this.index()] ?? null;
        this.start.set(track ? { track, at, autoplay: true, serial: ++this.serial } : null);
        this.shell.playing.set(Boolean(track));
        this.keep();
        if (this.tracks().length - this.index() - 1 <= AHEAD && this.more()) void this.loadMore();
    }

    private update(state: QueueState): void {
        this.state.set(tracks.trimmed(state, MAX_TRACKS));
        this.keep();
    }

    /** The audio files of the folder's next page, added at the end (once at a time). */
    private loadMore(): Promise<void> {
        const source = this.source();
        if (!source || source.done) return Promise.resolve();
        this.loading ??= nextPage(this.api, source)
            .then((read) => {
                this.source.set(read.source);
                if (read.files.length) this.update(tracks.appended(this.state(), read.files));
            })
            .catch(() => this.source.set({ ...source, done: true }))
            .finally(() => (this.loading = null));
        return this.loading;
    }

    /** A track known by its path only (a queue kept from the last visit): its tags and playback, from the server. */
    private async describe(track: QueueTrack): Promise<void> {
        try {
            const { item } = await this.api.properties(track.item.path);
            const described = { ...track, item };
            this.state.update((state) => ({
                ...state,
                tracks: state.tracks.map((t) => (t.key === track.key ? described : t)),
            }));
            const start = this.start();
            if (start?.track.key === track.key) this.start.set({ ...start, track: described });
        } catch {
            // Gone or not allowed any more: the player says it can't play it, and the queue goes on.
        }
    }
}
