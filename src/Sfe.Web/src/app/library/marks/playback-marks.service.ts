import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { ToastService } from '../../core/feedback/toast.service';
import { icu } from '../../core/i18n/icu';
import { LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { isPartial } from '../../files/partial-files';
import { ListingStore } from '../listing.store';
import { MAX_MARKED_AT_ONCE, PlaybackState, PlaybackSummary } from './file-mark.models';
import { readDocument } from './read-documents';

/**
 * How far the account played the library's video and audio files, and read its PDFs and books
 * (agents/docs/features/watched-and-resume.md): the
 * listing's items carry it as the server gave it; what this tab learnt since (the player's reports, Mark as watched)
 * is kept here, by path, and wins. Files of connections have none.
 */
@Injectable({ providedIn: 'root' })
export class PlaybackMarks {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly store = inject(ListingStore);
    private readonly toasts = inject(ToastService);

    /** What this tab learnt, by path (null: forgotten). */
    private readonly changed = signal<ReadonlyMap<string, PlaybackSummary | null>>(new Map());

    /** The session keeps playback here: an account with the right, in the library. */
    readonly enabled = computed(() => this.config.can(Rights.playback) && !this.config.place());

    /**
     * `item` is a video or audio file, a PDF or a book of the library whose playback (or reading) the account keeps,
     * where the rules allow.
     */
    canTrack(item: LibraryItem | null | undefined): item is LibraryItem {
        return (
            !!item &&
            (item.kind === 'video' || item.kind === 'audio' || readDocument(item) !== null) &&
            !isPartial(item) &&
            this.enabled() &&
            this.store.can(Rights.playback, item)
        );
    }

    /** How far the account played `item`; null when never (or forgotten). */
    state(item: LibraryItem): PlaybackSummary | null {
        const changed = this.changed();
        return (changed.has(item.path) ? changed.get(item.path) : item.playback) ?? null;
    }

    watched(item: LibraryItem): boolean {
        return this.state(item)?.finished ?? false;
    }

    /** The share played (0 to 1) of a file started but not finished; null otherwise or when its length is unknown. */
    progress(item: LibraryItem): number | null {
        const state = this.state(item);
        const length = state?.duration ?? item.duration;
        if (!state || state.finished || !length || state.position <= 0) return null;
        return Math.min(1, state.position / length);
    }

    /** What the player reported, or the server answered: shown on the tiles at once. */
    show(states: PlaybackState[]): void {
        this.changed.update(
            (changed) =>
                new Map([...changed, ...states.map((s) => [s.path, s.finished || s.position > 0 ? s : null] as const)]),
        );
    }

    /** Marks the video and audio files, PDFs and books among `items` as watched (read), or forgets them; says so. */
    async setWatched(items: LibraryItem[], watched: boolean): Promise<void> {
        const files = items.filter((item) => this.canTrack(item));
        if (!files.length) return;
        const before = files.map((item) => ({ path: item.path, state: this.state(item) }));
        this.show(files.map((item) => ({ path: item.path, position: 0, duration: null, finished: watched })));
        try {
            for (let start = 0; start < files.length; start += MAX_MARKED_AT_ONCE) {
                const paths = files.slice(start, start + MAX_MARKED_AT_ONCE).map((item) => item.path);
                this.show(await this.api.setWatched({ paths, watched }));
            }
        } catch (error) {
            this.changed.update((changed) => new Map([...changed, ...before.map((b) => [b.path, b.state] as const)]));
            this.toasts.error($localize`Could not save what you watched: ${(error as Error).message}:reason:`);
            return;
        }
        this.toasts.success(this.doneText(files, watched));
    }

    /** "3 files marked as watched.", or as read when they are all documents. */
    private doneText(files: LibraryItem[], watched: boolean): string {
        const count = files.length;
        if (files.every((file) => readDocument(file)))
            return watched
                ? icu(
                      $localize`{count, plural, one {# document marked as read.} other {# documents marked as read.}}`,
                      {
                          count,
                      },
                  )
                : icu(
                      $localize`{count, plural, one {# document marked as unread.} \
other {# documents marked as unread.}}`,
                      { count },
                  );
        return watched
            ? icu($localize`{count, plural, one {# file marked as watched.} other {# files marked as watched.}}`, {
                  count,
              })
            : icu($localize`{count, plural, one {# file marked as unwatched.} other {# files marked as unwatched.}}`, {
                  count,
              });
    }
}
