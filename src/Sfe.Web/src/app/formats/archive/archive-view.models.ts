import { Injector, Type } from '@angular/core';
import { ArchiveItem } from '../../core/models/archive.models';
import { LibraryItem } from '../../core/models/models';
import { ArchiveListing } from '../format.models';
import { FileFormat } from '../formats';

/** Where the archive view is: asking for the list, waiting while the server reads it, showing it, or failed. */
export type ArchiveState = 'loading' | 'reading' | 'ready' | 'failed';

/** A search's results so far: `next` goes on; `searching` while a page is asked for; `folder`: in that folder only. */
export interface Found {
    query: string;
    folder: number | null;
    rows: ArchiveItem[];
    next: string | null;
    searching: boolean;
}

/** What the archive view shows by itself: pictures, videos (the app's player) and audio. */
export type Media = 'picture' | 'video' | 'audio';

/**
 * An entry shown in place of the list: a picture, video or audio (`media`), or a format's view of it, reading it from
 * the archive.
 */
export interface Viewing {
    entry: ArchiveItem;
    media: Media | null;
    /** Its row (previous / next go from it). */
    index: number;
    item: LibraryItem;
    format: FileFormat | null;
    component: Type<unknown> | null;
    injector: Injector | null;
    /** The document whose link opened it (Back returns there); null: opened from the list. */
    back: Viewing | null;
}

/** What a folder shows: its first page (totals, trail, flags) and the rows loaded so far. */
export interface Shown {
    listing: ArchiveListing;
    rows: ArchiveItem[];
    next: string | null;
}
