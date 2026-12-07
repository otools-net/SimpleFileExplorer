import { DestroyRef, inject, Injectable, signal, WritableSignal } from '@angular/core';
import type { ImageEditorDialog } from '../editor/image-editor.dialog';
import type { DeleteDialog } from '../files/deleting/delete.dialog';
import type { CompressDialog } from '../files/archives/compress.dialog';
import type { ExtractDialog } from '../files/archives/extract.dialog';
import type { BatchRenameDialog } from '../files/batch-rename.dialog';
import type { NameDialog } from '../files/name.dialog';
import type { PropertiesDialog } from '../files/properties/properties.dialog';
import type { TransferDialog } from '../files/transfers/transfer.dialog';
import type { VersionsDialog } from '../files/properties/versions.dialog';
import type { FileTagsDialog } from '../tags/file-tags.dialog';
import type { FilesTagsDialog } from '../tags/files-tags.dialog';
import type { ScopeTagsDialog } from '../tags/scope-tags.dialog';
import type { TagEditorDialog } from '../tags/tag-editor.dialog';
import type { TagManagerDialog } from '../tags/tag-manager.dialog';
import type { ViewerComponent } from './viewer/viewer.component';
import type { RemoveFromIndexDialog } from './scan/remove-from-index.dialog';
import type { FolderExclusionsDialog } from './scan/folder-exclusions.dialog';
import type { SearchHelpDialog } from './topbar/search-help.dialog';
import type { SearchFiltersDialog } from './search-filters/search-filters.dialog';
import type { SearchLinkDialog } from './quick-links/search-link.dialog';
import type { PhoneLinkDialog } from './phone-link/phone-link.dialog';
import type { FolderTreeSheetDialog } from './folder-tree/folder-tree-sheet.dialog';
import type { ShareDialog } from '../sharing/share.dialog';
import type { CollectionDialog } from '../collections/collection.dialog';

/**
 * The dialogs of the listing page, which register themselves here when they are created, so that any part of the
 * page can open one: `dialogs.tagManager()?.open()`.
 */
@Injectable({ providedIn: 'root' })
export class Dialogs {
    readonly viewer = signal<ViewerComponent | null>(null);
    readonly scopeTags = signal<ScopeTagsDialog | null>(null);
    readonly fileTags = signal<FileTagsDialog | null>(null);
    readonly filesTags = signal<FilesTagsDialog | null>(null);
    readonly tagEditor = signal<TagEditorDialog | null>(null);
    readonly tagManager = signal<TagManagerDialog | null>(null);
    readonly removeFromIndex = signal<RemoveFromIndexDialog | null>(null);
    /** Scans and previews… of a folder. */
    readonly folderExclusions = signal<FolderExclusionsDialog | null>(null);
    readonly imageEditor = signal<ImageEditorDialog | null>(null);
    readonly searchHelp = signal<SearchHelpDialog | null>(null);
    /** The filter panel of the search box. */
    readonly searchFilters = signal<SearchFiltersDialog | null>(null);
    /** Save this search, and Rename of a saved search. */
    readonly searchLink = signal<SearchLinkDialog | null>(null);
    /** New folder and Rename. */
    readonly name = signal<NameDialog | null>(null);
    readonly delete = signal<DeleteDialog | null>(null);
    /** Move to… and Copy to…, and the confirmation of a paste or a drop. */
    readonly transfer = signal<TransferDialog | null>(null);
    /** Extract… of an archive (from its menu or the archive viewer). */
    readonly extract = signal<ExtractDialog | null>(null);
    /** Compress… of files and folders into a zip. */
    readonly compress = signal<CompressDialog | null>(null);
    readonly properties = signal<PropertiesDialog | null>(null);
    /** Previous versions of a file. */
    readonly versions = signal<VersionsDialog | null>(null);
    /** Several items renamed at once. */
    readonly batchRename = signal<BatchRenameDialog | null>(null);
    /** Open on your phone… (a QR code of the page's address). */
    readonly phoneLink = signal<PhoneLinkDialog | null>(null);
    /** The folder tree, on narrow screens (the sidebar's pane elsewhere). */
    readonly folderTree = signal<FolderTreeSheetDialog | null>(null);
    /** Share…: a public link to items, a folder or a search's results. */
    readonly share = signal<ShareDialog | null>(null);
    /** Add to collection…, and the name of a new or renamed collection, and its deletion. */
    readonly collection = signal<CollectionDialog | null>(null);

    /**
     * Closes the open dialogs, e.g. before searching for a tag picked in one; none when the viewer shows a file with
     * changes the person keeps (false then).
     */
    closeAll(): boolean {
        if (this.viewer()?.confirmLeave() === false) return false;
        for (const dialog of document.querySelectorAll('dialog[open]')) (dialog as HTMLDialogElement).close();
        return true;
    }
}

/** Registers `dialog` in its `slot` of Dialogs for as long as it exists; call from its constructor. */
export function registerDialog<T>(slot: (dialogs: Dialogs) => WritableSignal<T | null>, dialog: T): void {
    const target = slot(inject(Dialogs));
    target.set(dialog);
    inject(DestroyRef).onDestroy(() => {
        if (target() === dialog) target.set(null);
    });
}
