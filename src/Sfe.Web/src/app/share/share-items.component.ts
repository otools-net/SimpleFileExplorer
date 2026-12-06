import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { formatDate, formatSize, joinParts, kindIcon } from '../core/format';
import { IconComponent } from '../shared/icon.component';
import { SharedItem } from './share.models';
import { SharedFiles } from './share-file-source';
import { shareTexts } from './share-texts';
import { ShareThumbDirective } from './share-thumb.directive';

/** How a share's files are laid out: tiles with their previews, or lines with their details. */
export type ShareLayout = 'grid' | 'list';

/** What a tile or a line of a file shows and where its links lead. */
export interface ShownFile {
    item: SharedItem;
    icon: string;
    meta: string;
    size: string;
    date: string;
    /** Its preview's address, for pictures and videos. */
    thumbnail: string | null;
    /** Where its link leads: the file shown by the browser, or saved; null when neither is given. */
    href: string | null;
    download: string | null;
    /** `''` when the link saves the file (its `download` attribute), else null. */
    saves: '' | null;
}

/**
 * A folder of a share, or its items: the folders (when the share shows them), then the files as tiles or lines.
 * A click on a file asks the page to show it (`openFile`), which shows it in the viewer or lets the link do its
 * work; the app's own listing (selection, menus, tags) is not used here.
 */
@Component({
    selector: 'sfe-share-items',
    imports: [IconComponent, ShareThumbDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './share-items.component.html',
})
export class ShareItemsComponent {
    readonly folders = input.required<SharedItem[]>();
    readonly items = input.required<SharedItem[]>();
    readonly layout = input<ShareLayout>('grid');
    readonly files = input.required<SharedFiles>();
    /** Whether a file is shown by the viewer (else its link opens or saves it). */
    readonly viewable = input.required<(item: SharedItem) => boolean>();
    readonly openFolder = output<SharedItem>();
    readonly openFile = output<SharedItem>();
    readonly downloaded = output<void>();

    protected readonly texts = shareTexts;
    protected readonly folderIcon = kindIcon.directory;
    protected readonly shown = computed(() => this.items().map((item) => this.describe(item)));

    /** A file's link: shown in the viewer when it has one (the link's own action is stopped then). */
    protected open(event: MouseEvent, file: ShownFile): void {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
        if (this.viewable()(file.item)) {
            event.preventDefault();
            this.openFile.emit(file.item);
        } else if (file.saves !== null) this.downloaded.emit();
    }

    protected markDownloaded(): void {
        this.downloaded.emit();
    }

    private describe(item: SharedItem): ShownFile {
        const files = this.files();
        const download = files.canDownload() ? files.api.raw(files.id(), item.path, true) : null;
        const previewed = item.kind === 'image' || item.kind === 'video';
        const size = formatSize(item.size);
        const date = formatDate(item.modified);
        const href = this.viewable()(item) ? files.api.raw(files.id(), item.path) : download;
        return {
            item,
            icon: kindIcon[item.kind],
            meta: joinParts([size, date]),
            size,
            date,
            thumbnail: previewed ? files.api.thumbnail(files.id(), item.path) : null,
            href,
            download,
            saves: href !== null && href === download ? '' : null,
        };
    }
}
