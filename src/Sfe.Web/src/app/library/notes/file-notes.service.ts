import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { FileNote, LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { isPartial } from '../../files/partial-files';
import { ListingStore } from '../listing.store';

/** The most characters a description holds (`FileNote.MaxTextLength` on the server). */
export const MAX_NOTE_LENGTH = 10_000;

/**
 * The files' descriptions (agents/docs/features/descriptions.md): one per file, shared by the space. The listing's
 * items say which files have one (`described`); the descriptions read or written in this tab are kept here by path,
 * so the details panel, the properties and the viewer show the same text, and a description written in one shows in
 * the others at once. Files of connections have none.
 */
@Injectable({ providedIn: 'root' })
export class FileNotes {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);

    /** The descriptions read or written in this tab, by path (a `text` of null: the file has none). */
    private readonly notes = signal<ReadonlyMap<string, FileNote>>(new Map());
    private readonly describing = computed(() => this.config.can(Rights.describeFiles) && !this.config.place());

    /** `item` is a file of the library (not one being written): it can have a description. */
    isLibraryFile(item: LibraryItem | null | undefined): item is LibraryItem {
        return !!item && item.kind !== 'directory' && !this.config.place() && !isPartial(item);
    }

    /** The session may write the description of `item`: a file of the library, where the folder rules allow it. */
    canDescribe(item: LibraryItem | null | undefined): item is LibraryItem {
        return this.isLibraryFile(item) && this.describing() && this.store.can(Rights.describeFiles, item);
    }

    /** `item` has a description, as this tab last knew it. */
    isDescribed(item: LibraryItem): boolean {
        const known = this.notes().get(item.path);
        return known ? known.text !== null : Boolean(item.described);
    }

    /** The description of `path` known in this tab; undefined when it wasn't read yet. */
    known(path: string): FileNote | undefined {
        return this.notes().get(path);
    }

    /** Keeps a description that another answer gave (the properties, the details panel). */
    remember(note: FileNote): void {
        this.notes.update((notes) => new Map(notes).set(note.path, note));
    }

    /** Reads the description of `path` from the server, and keeps it. */
    async load(path: string, signal?: AbortSignal): Promise<FileNote> {
        const note = await this.api.fileNote(path, signal);
        if (!signal?.aborted) this.remember({ ...note, path });
        return note;
    }

    /** Writes the description of `path` (a text of spaces only takes it away), and keeps what the server answers. */
    async save(path: string, text: string): Promise<FileNote> {
        const note = await this.api.setFileNote(path, text);
        this.remember({ ...note, path });
        return note;
    }
}
