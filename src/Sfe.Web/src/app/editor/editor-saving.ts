import { signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { ToastService } from '../core/feedback/toast.service';
import { LibraryItem } from '../core/models/models';
import { ListingStore } from '../library/listing.store';
import { whileBusy } from '../shared/busy.directive';
import { EditedImageAccess, isSavedImage } from './editor.models';
import { changedElsewhereQuestion, notSavedToast, savedCopyToast, savedOverToast } from './editor-texts';
import { encode, outputType } from './edits';
import { CopyPlace, rememberCopyPlace } from './copy-places';

/** What saving reads of the picture editor, and what it tells it. */
export interface EditorSavingHost {
    item(): LibraryItem | null;
    /** The version opened and whether this account may save over it (null: not known, or not allowed). */
    access(): EditedImageAccess | null;
    /** The editing session: its first save over the picture keeps the version before in the trash. */
    session(): string;
    /** The picture to save, the pending edits applied; null when there is nothing to save. */
    edited(): HTMLCanvasElement | null;
    /** Saved: the editor closes without asking. */
    saved(): void;
}

/**
 * The picture editor's saves: the result encoded in the browser (the original's format when a canvas writes it, at
 * the editor's quality), sent as a new file (`copy`) or over the original (`over`, from the version opened; asked
 * again when it changed meanwhile), and the toast that says what happened.
 */
export class EditorSaving {
    readonly saving = signal(false);

    constructor(
        private readonly api: Api,
        private readonly store: ListingStore,
        private readonly config: ConfigService,
        private readonly toasts: ToastService,
        private readonly host: EditorSavingHost,
    ) {}

    /** Saves the edited picture as a new file, in `place` (the server's default without one), remembered. */
    async copy(place?: CopyPlace): Promise<void> {
        const item = this.host.item();
        const result = this.host.edited();
        if (!item || !result) return;
        if (place) rememberCopyPlace(place);
        try {
            const saved = await whileBusy(this.saving, async () =>
                this.api.saveEditedImage(item.path, await this.encode(item, result), place),
            );
            this.host.saved();
            this.toasts.success(savedCopyToast(saved.path, saved, saved.size), { timeout: 8000 });
        } catch (error) {
            this.toasts.error(notSavedToast((error as Error).message));
        }
    }

    /**
     * Saves the edited picture over the original, if it is still the version opened; when it changed meanwhile,
     * asks before saving over it anyway (`force`).
     */
    async over(force = false): Promise<void> {
        const item = this.host.item();
        const access = this.host.access();
        const result = this.host.edited();
        if (!item || !access?.overwrite || !result) return;
        try {
            const saved = await whileBusy(this.saving, async () =>
                this.api.saveEditedImageOver(
                    item.path,
                    await this.encode(item, result),
                    this.host.session(),
                    force ? '*' : access.version,
                ),
            );
            if (!isSavedImage(saved)) {
                this.toasts.error(notSavedToast(saved.detail));
                return;
            }
            this.store.applySaved(item.path, {
                size: saved.size,
                modified: saved.modified,
                width: saved.width,
                height: saved.height,
            });
            this.host.saved();
            this.toasts.success(savedOverToast(item.name, saved, saved.size, access.permanent), { timeout: 8000 });
        } catch (error) {
            if (error instanceof ApiError && error.status === 412) {
                if (confirm(changedElsewhereQuestion())) await this.over(true);
            } else this.toasts.error(notSavedToast((error as Error).message));
        }
    }

    private encode(item: LibraryItem, result: HTMLCanvasElement): Promise<Blob> {
        return encode(result, outputType(item.name), this.config.config()?.editor?.quality ?? 92);
    }
}
