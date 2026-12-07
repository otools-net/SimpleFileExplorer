import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { ConfigService } from '../../core/config.service';
import { parentPath, baseName } from '../../core/paths';
import { Rights } from '../../core/rights';
import { folderBrowser, FolderBrowserComponent } from '../../files/folder-browser.component';
import { UploadQueue } from '../../files/uploads/uploads';
import { ListingStore } from '../../library/listing.store';
import { valueOf } from '../../shared/events';
import { SheetComponent } from '../../shared/sheet.component';
import { PlayQueue } from './play-queue';
import { playlistName, playlistText } from './playlist-text';

/**
 * Save the queue as a playlist… (agents/docs/features/playlists.md): an `.m3u8` file with the queue's tracks, written
 * in a folder that the person picks. The file is uploaded as any other (the right `files.upload` there; a name taken
 * is asked about in the uploads panel), so nothing new is stored on the server.
 */
@Component({
    selector: 'sfe-save-playlist-dialog',
    imports: [FolderBrowserComponent, SheetComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './save-playlist.dialog.html',
})
export class SavePlaylistDialog {
    private readonly queue = inject(PlayQueue);
    private readonly uploads = inject(UploadQueue);
    private readonly store = inject(ListingStore);
    private readonly config = inject(ConfigService);
    private readonly sheet = viewChild.required<SheetComponent>('sheet');

    protected readonly browser = folderBrowser();
    protected readonly name = signal('');
    protected readonly targetName = computed(() => baseName(this.browser.target()) || this.config.libraryName());
    /** Why it can't be saved yet; null when it can. */
    protected readonly problem = computed(() => {
        const name = this.name().trim();
        if (!name) return $localize`Give the playlist a name.`;
        if (/[\\/:*?"<>|]/.test(name)) return $localize`A name can't hold \\ / : * ? " < > |.`;
        if (!this.browser.listing())
            return this.browser.loading() ? $localize`Reading the folder…` : $localize`Pick a folder.`;
        if (!this.browser.allows(Rights.uploadFiles))
            return $localize`You may not add files to this folder. Pick another folder.`;
        return null;
    });

    /** Opens the dialog in the folder listed, or the folder of the track playing. */
    open(): void {
        const route = this.store.route();
        const playing = this.queue.tracks()[this.queue.index()]?.item.path;
        const start = !route.c && !route.q ? route.path : playing ? parentPath(playing) : '';
        this.browser.reset(start);
        void this.browser.browse(start);
        this.name.set($localize`:the name proposed for a playlist saved from the queue:My playlist`);
        this.sheet().open();
    }

    protected value(event: Event): string {
        return valueOf(event);
    }

    protected save(): void {
        if (this.problem()) return;
        const folder = this.browser.target();
        const name = playlistName(this.name());
        const text = playlistText(
            this.queue.tracks().map((track) => track.item),
            folder,
        );
        const file = new File([text], name, { type: 'audio/x-mpegurl' });
        void this.uploads.add([{ file, name }], folder, null);
        this.sheet().close();
    }
}
