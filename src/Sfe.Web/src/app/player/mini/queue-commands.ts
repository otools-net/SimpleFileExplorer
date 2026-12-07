import { inject, Injectable } from '@angular/core';
import { ItemCommand, ItemCommandId, ItemMenuEntry, ItemScope } from '../../files/commands/item-scope';
import { LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { ListingStore } from '../../library/listing.store';
import { isPlayable } from './playable';
import { isPlaylist } from '../../formats/playlist/playlist-files';
import { MiniPlayerShell } from './mini-player-shell';

/**
 * Play the music in this folder, Play the playlist, Play after the current track and Add to queue, for
 * `ItemCommands` (the item menu, the selection bar's "⋯", the viewer's ⋮), the folder's menu and folder links
 * (agents/docs/features/mini-player.md). In the first download: the queue itself loads when one of them runs. Files of
 * the library only (not of connections), with the right to open them.
 */
@Injectable({ providedIn: 'root' })
export class QueueCommands {
    private readonly shell = inject(MiniPlayerShell);
    private readonly store = inject(ListingStore);

    readonly commands: Partial<Record<ItemCommandId, ItemCommand>> = {
        playFolder: (scope) => this.playFolder(scope),
        playPlaylist: (scope) => this.playPlaylist(scope),
        playAfter: (scope) => this.playAfter(scope),
        addToQueue: (scope) => this.addToQueue(scope),
    };

    private playFolder(scope: ItemScope): ItemMenuEntry | null {
        const folder = scope.item;
        if (scope.targets.length > 1 || folder.kind !== 'directory' || !this.allowed(folder)) return null;
        if (this.listedWithoutMusic(folder.path)) return null;
        return {
            id: 'playFolder',
            label: $localize`Play the music in this folder`,
            icon: 'audio',
            title: $localize`Play the audio files of this folder one after another in the music player. The folders \
inside it are left out.`,
            run: () => this.shell.run((queue) => queue.playFolder(folder.path)),
        };
    }

    private playPlaylist(scope: ItemScope): ItemMenuEntry | null {
        const file = scope.item;
        if (scope.targets.length > 1 || !isPlaylist(file) || !this.allowed(file)) return null;
        return {
            id: 'playPlaylist',
            label: $localize`Play the playlist`,
            icon: 'audio',
            title: $localize`Play the audio files of this playlist one after another in the music player.`,
            run: () => this.shell.run((queue) => queue.playPlaylist(file.path)),
        };
    }

    private playAfter(scope: ItemScope): ItemMenuEntry | null {
        const files = this.files(scope);
        if (!files.length || !this.shell.playing()) return null;
        return {
            id: 'playAfter',
            label: $localize`Play after the current track`,
            icon: 'play-next',
            title:
                files.length > 1
                    ? $localize`Play the selected audio files right after the track that the music player plays now.`
                    : $localize`Play this audio file right after the track that the music player plays now.`,
            run: () => this.shell.run((queue) => queue.playNext(files)),
        };
    }

    private addToQueue(scope: ItemScope): ItemMenuEntry | null {
        const files = this.files(scope);
        if (!files.length) return null;
        return {
            id: 'addToQueue',
            label: $localize`Add to queue`,
            icon: 'plus',
            title:
                files.length > 1
                    ? $localize`Add the selected audio files to the end of the music player's queue.`
                    : $localize`Add this audio file to the end of the music player's queue.`,
            run: () => this.shell.run((queue) => queue.add(files)),
        };
    }

    /** `path` is the folder listed, every item of it is loaded and none is an audio file. */
    private listedWithoutMusic(path: string): boolean {
        const store = this.store;
        const listed = !store.route().q && store.route().path === path && store.status() === 'ready';
        return listed && !store.hasMore() && !store.items().some(isPlayable);
    }

    /** The audio files among the targets that the queue can play. */
    private files(scope: ItemScope): LibraryItem[] {
        return scope.targets.filter((target) => isPlayable(target) && this.allowed(target));
    }

    private allowed(item: LibraryItem): boolean {
        const route = this.store.route();
        return !route.c && !route.all && this.store.can(Rights.viewFiles, item);
    }
}
