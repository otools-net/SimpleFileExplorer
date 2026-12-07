import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LazyStyles } from '../core/browser/lazy-styles';
import { ImageEditorDialog } from '../editor/image-editor.dialog';
import { BatchRenameDialog } from '../files/batch-rename.dialog';
import { CompressDialog } from '../files/archives/compress.dialog';
import { DeleteDialog } from '../files/deleting/delete.dialog';
import { ExtractDialog } from '../files/archives/extract.dialog';
import { NameDialog } from '../files/name.dialog';
import { PropertiesDialog } from '../files/properties/properties.dialog';
import { TransferDialog } from '../files/transfers/transfer.dialog';
import { VersionsDialog } from '../files/properties/versions.dialog';
import { FileTagsDialog } from '../tags/file-tags.dialog';
import { FilesTagsDialog } from '../tags/files-tags.dialog';
import { ScopeTagsDialog } from '../tags/scope-tags.dialog';
import { TagEditorDialog } from '../tags/tag-editor.dialog';
import { TagManagerDialog } from '../tags/tag-manager.dialog';
import { FolderExclusionsDialog } from './scan/folder-exclusions.dialog';
import { RemoveFromIndexDialog } from './scan/remove-from-index.dialog';
import { SearchLinkDialog } from './quick-links/search-link.dialog';
import { PhoneLinkDialog } from './phone-link/phone-link.dialog';
import { FolderTreeSheetDialog } from './folder-tree/folder-tree-sheet.dialog';
import { ShareDialog } from '../sharing/share.dialog';
import { CollectionDialog } from '../collections/collection.dialog';

/**
 * The dialogs of the listing page (each registers itself in `Dialogs`). The page shows them in a `@defer` block, so
 * that their code is a chunk of its own, loaded right after the page is shown rather than with the app: callers open
 * them with `dialogs.name()?.…`, and menus offer them once registered. The viewer is not one of them: a click on a
 * file must find it at once.
 */
@Component({
    selector: 'sfe-listing-dialogs',
    imports: [
        FileTagsDialog,
        FilesTagsDialog,
        ScopeTagsDialog,
        TagEditorDialog,
        TagManagerDialog,
        RemoveFromIndexDialog,
        FolderExclusionsDialog,
        ImageEditorDialog,
        NameDialog,
        DeleteDialog,
        TransferDialog,
        ExtractDialog,
        CompressDialog,
        PropertiesDialog,
        VersionsDialog,
        BatchRenameDialog,
        SearchLinkDialog,
        PhoneLinkDialog,
        FolderTreeSheetDialog,
        ShareDialog,
        CollectionDialog,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    template: `
        <sfe-file-tags />
        <sfe-files-tags />
        <sfe-scope-tags />
        <sfe-tag-editor />
        <sfe-tag-manager />
        <sfe-remove-from-index />
        <sfe-folder-exclusions />
        <sfe-name-dialog />
        <sfe-delete-dialog />
        <sfe-transfer-dialog />
        <sfe-extract-dialog />
        <sfe-compress-dialog />
        <sfe-properties-dialog />
        <sfe-versions-dialog />
        <sfe-batch-rename-dialog />
        <sfe-search-link-dialog />
        <sfe-phone-link-dialog />
        <sfe-folder-tree-sheet />
        <sfe-share-dialog />
        <sfe-collection-dialog />
        <!-- Shown after the viewer (this component follows it): it opens over it. -->
        <sfe-image-editor />
    `,
})
export class ListingDialogsComponent {
    constructor() {
        // The picture editor's styles come with its code, rather than with the first page.
        void inject(LazyStyles).load('editor');
        // The viewer's video player is deferred there (a chunk of its own): fetched now, with these, so that the
        // first video opened shows its player as fast as when it came with the page.
        void import('../player/video-player.component');
    }
}
