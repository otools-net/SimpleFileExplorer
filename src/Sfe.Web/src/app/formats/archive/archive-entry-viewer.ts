import { Injector, signal, Type } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ArchiveItem } from '../../core/models/archive.models';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { FILE_SOURCE, FileSource } from '../file-source';
import { FILE_VIEW_HOST, FileFormat, FileViewHost } from '../formats';
import { entryItem, filePlace, linkedEntry } from './archive-entries';
import { archiveTexts } from './archive-texts';
import { Media, Viewing } from './archive-view.models';

/** What the in-place viewing of an archive's entries needs from its view. */
export interface ArchiveViewerHost {
    api: Api;
    toasts: ToastService;
    /** The view's injector: the parent of each entry's view. */
    injector: Injector;
    /** What the archive's own view may do (an entry's view may only read). */
    fileHost: FileViewHost;
    archivePath(): string;
    unlock(): string | null;
    canDownload(): boolean;
    /** The rows of the list (previous / next go through them). */
    rows(): ArchiveItem[];
    /** A row's path in the archive; null when unknown. */
    pathIn(entry: ArchiveItem): string | null;
    url(entry: ArchiveItem, download: boolean): string;
    /** The element the entry is shown in (focused when one is shown). */
    entryView(): HTMLElement | undefined;
    /** The row `index` selected (previous / next). */
    select(index: number): void;
    /** Back to the list as it was, the row `index` selected and scrolled to. */
    backToList(index: number): void;
}

/**
 * An archive's entries shown in place of its list: pictures, videos and audio by the view itself, other formats by
 * their view (loaded on demand), reading the entry from the archive; previous / next through the list, and Back.
 */
export class ArchiveEntryViewer {
    /** An entry shown in place of the list (Back: the list as it was). */
    readonly viewing = signal<Viewing | null>(null);
    /**
     * The video or audio shown can't be played (a format the browser doesn't read, too large unpacked): its download is
     * offered.
     */
    readonly cannotPlay = signal(false);

    private readonly components = new Map<string, Promise<Type<unknown>>>();

    /** What an entry's view may do: read it (and save it with the right to download); never write. */
    private readonly entryHost: FileViewHost = {
        place: 'viewer',
        can: (right) => (right === Rights.viewFiles || right === Rights.download) && this.host.fileHost.can(right),
        // A link of a document to another file of the archive: shown in its place, Back returning to the document.
        open: (item) => void this.show(linkedEntry(item.path), -1, this.viewing()),
    };

    constructor(private readonly host: ArchiveViewerHost) {}

    /**
     * How an entry is shown in place: a picture, a video (seeking in it when the zip stores it), audio, a format (text,
     * PDF…), or null (a new tab, a download).
     */
    placeOf(entry: ArchiveItem): FileFormat | Media | null {
        if (entry.kind !== 'file' || !this.host.canDownload() || (entry.encrypted && !this.host.unlock())) return null;
        return filePlace(this.host.archivePath(), entry);
    }

    /** Shows `entry` in place of the list; its format's view loaded on demand, reading it from the archive. */
    async show(shown: ArchiveItem, index: number, back: Viewing | null = null): Promise<void> {
        const place = this.placeOf(shown);
        if (!place) return;
        const entry: ArchiveItem = { ...shown, at: this.host.pathIn(shown) };
        const item = entryItem(this.host.archivePath(), entry);
        this.cannotPlay.set(false);
        if (typeof place === 'string') {
            this.viewing.set({ entry, media: place, index, item, format: null, component: null, injector: null, back });
            this.focusEntry();
            return;
        }
        const injector = Injector.create({
            providers: [
                { provide: FILE_VIEW_HOST, useValue: this.entryHost },
                { provide: FILE_SOURCE, useValue: this.entrySource(entry) },
            ],
            parent: this.host.injector,
        });
        const viewing: Viewing = { entry, media: null, index, item, format: place, component: null, injector, back };
        this.viewing.set(viewing);
        this.focusEntry();
        await this.loadView(viewing, place);
    }

    /** Back to the document whose link opened it, else to the list as it was, the entry's row selected. */
    close(): void {
        const viewing = this.viewing();
        if (!viewing) return;
        this.cannotPlay.set(false);
        if (viewing.back) {
            this.viewing.set(viewing.back);
            this.focusEntry();
            return;
        }
        this.viewing.set(null);
        this.host.backToList(viewing.index);
    }

    /**
     * The row of the next entry shown in place, before (-1) or after (1) the one shown, among the rows loaded; null at
     * an end.
     */
    neighbour(direction: -1 | 1): number | null {
        const viewing = this.viewing();
        if (!viewing) return null;
        const rows = this.host.rows();
        if (viewing.index < 0) return null;
        for (let index = viewing.index + direction; index >= 0 && index < rows.length; index += direction) {
            if (rows[index] && this.placeOf(rows[index]) !== null) return index;
        }
        return null;
    }

    /** The entry before (-1) or after (1) the one shown, shown in its place and its row selected. */
    step(direction: -1 | 1): void {
        const index = this.neighbour(direction);
        if (index !== null) {
            this.host.select(index);
            void this.show(this.host.rows()[index], index);
        }
    }

    /**
     * A key pressed while an entry is shown. Its view keeps its keys (an editor, a find box); the bar and a picture:
     * Esc back, ← → the files around.
     */
    onKeydown(event: KeyboardEvent): void {
        const target = event.target as HTMLElement;
        if (event.defaultPrevented || target.closest('input, textarea, [contenteditable="true"], .cm-editor')) return;
        if (event.key === 'Escape') {
            event.preventDefault();
            this.close();
        } else if (this.viewing()?.media === 'picture' && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
            event.preventDefault();
            this.step(event.key === 'ArrowLeft' ? -1 : 1);
        }
    }

    /** The format's view, loaded once per format; shown if the entry is still the one shown. */
    private async loadView(viewing: Viewing, format: FileFormat): Promise<void> {
        if (!('load' in format.view)) return;
        let loading = this.components.get(format.id);
        if (!loading) this.components.set(format.id, (loading = format.view.load()));
        try {
            const component = await loading;
            if (this.viewing() === viewing) this.viewing.set({ ...viewing, component });
        } catch {
            this.components.delete(format.id);
            if (this.viewing() === viewing) {
                this.viewing.set(null);
                this.host.toasts.error(archiveTexts.viewerNotLoaded());
            }
        }
    }

    /** Reads `entry` from the archive, with the unlock given (the view's requests and addresses). */
    private entrySource(entry: ArchiveItem): FileSource {
        const url = (path: string) => this.host.url(linkedEntry(path), false);
        return {
            library: false,
            textFile: (_item, signal, encoding) =>
                this.host.api.archiveText(
                    this.host.archivePath(),
                    entry.id > 0 ? entry.id : (entry.at ?? ''),
                    { encoding, unlock: this.host.unlock() },
                    signal,
                ),
            original: () => this.host.url(entry, false),
            download: () => (this.host.canDownload() ? this.host.url(entry, true) : null),
            documents: {
                path: entry.at ?? null,
                links: {
                    file: url,
                    view: url,
                    folder: url,
                    viewable: (path) => this.placeOf(linkedEntry(path)) !== null,
                },
            },
        };
    }

    private focusEntry(): void {
        setTimeout(() => this.host.entryView()?.focus({ preventScroll: true }));
    }
}
