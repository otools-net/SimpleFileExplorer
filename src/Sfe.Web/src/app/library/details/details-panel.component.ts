import {
    ChangeDetectionStrategy,
    Component,
    computed,
    effect,
    inject,
    linkedSignal,
    signal,
    ViewEncapsulation,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { formatDate, formatDuration, formatResolution, joinParts } from '../../core/format';
import { FileDetails, FileNote, LibraryItem } from '../../core/models/models';
import { FolderTotals } from '../../files/file.models';
import { PhotoDetailsComponent } from '../../files/properties/photo-details.component';
import { MusicDetailsComponent } from '../../files/properties/music-details.component';
import { folderOf, itemKind, sizeText, totalsText } from '../../files/properties/properties-texts';
import { versionCount } from '../../files/properties/version-texts';
import { Rights } from '../../core/rights';
import { IconComponent } from '../../shared/icon.component';
import { Dialogs } from '../dialogs.service';
import { PreviewsService } from '../items/previews.service';
import { ListingStore } from '../listing.store';
import { ViewerMarksComponent } from '../marks/viewer-marks.component';
import { FileNoteComponent } from '../notes/file-note.component';
import { FileNotes } from '../notes/file-notes.service';
import { DetailsTagsComponent } from './details-tags.component';
import { DetailsPanel } from './details-panel.service';
import { DetailsResizeDirective } from './details-resize.directive';
import { resultsText, selectedText, selectionHolds, selectionSize, sharesText } from './details-texts';

/** How long (ms) the selection must stay before its details are asked: arrows held down ask once. */
const SETTLE = 150;

/** What the panel describes: the item selected, the folder listed, several items, or a list (search, connection). */
export type DetailsTarget =
    | { kind: 'one'; item: LibraryItem }
    | { kind: 'folder'; path: string }
    | { kind: 'many'; items: LibraryItem[] }
    | { kind: 'listing' };

/** The answer for a path, or why there is none. */
interface Loaded {
    path: string;
    details: FileDetails | null;
    error: string | null;
}

/**
 * The details panel (agents/docs/features/details-panel.md): on the right of the listing, it follows the selection.
 * One item: its properties, preview, tags, heart and stars (changed in place), versions, public links and photo
 * details; several: how many and their size; none: the folder listed. One request per item (`GET files/details`),
 * asked once the selection settles; the photo details read from the file come after. A chunk of its own.
 */
@Component({
    selector: 'sfe-details-panel',
    imports: [
        IconComponent,
        RouterLink,
        PhotoDetailsComponent,
        MusicDetailsComponent,
        ViewerMarksComponent,
        DetailsTagsComponent,
        DetailsResizeDirective,
        FileNoteComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/details-panel.css',
    templateUrl: './details-panel.component.html',
})
export class DetailsPanelComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly dialogs = inject(Dialogs);
    private readonly previews = inject(PreviewsService);
    protected readonly store = inject(ListingStore);
    protected readonly panel = inject(DetailsPanel);
    private readonly notes = inject(FileNotes);

    protected readonly target = computed<DetailsTarget>(() => {
        const selected = this.store.selectedItems();
        if (selected.length > 1) return { kind: 'many', items: selected };
        if (selected.length === 1) return { kind: 'one', item: selected[0] };
        const { path, q } = this.store.route();
        return q || this.config.place() ? { kind: 'listing' } : { kind: 'folder', path };
    });
    /** The path whose details are asked; null when nothing is (several items, a list, a connection's file). */
    protected readonly requestPath = computed(() => {
        const target = this.target();
        if (target.kind === 'folder') return target.path;
        return target.kind === 'one' && !this.config.place() ? target.item.path : null;
    });
    private readonly loaded = signal<Loaded | null>(null);
    protected readonly details = computed(() => {
        const loaded = this.loaded();
        return loaded && loaded.path === this.requestPath() ? loaded.details : null;
    });
    protected readonly error = computed(() => {
        const loaded = this.loaded();
        return loaded && loaded.path === this.requestPath() ? loaded.error : null;
    });
    /** The selected item as the listing has it (its tags, heart and stars follow the changes made anywhere). */
    protected readonly item = computed(() => {
        const target = this.target();
        return target.kind === 'one' ? target.item : null;
    });
    protected readonly showTags = computed(() => this.config.can(Rights.viewTags));
    protected readonly isFile = computed(() => {
        const item = this.item() ?? this.details()?.item;
        return item !== undefined && item !== null && item.kind !== 'directory';
    });

    protected readonly heading = computed(() => {
        const target = this.target();
        if (target.kind === 'many') return selectedText(target.items.length);
        if (target.kind === 'listing') return this.store.searching() ? $localize`Search results` : '';
        return this.item()?.name ?? this.details()?.item.name ?? '';
    });
    protected readonly kind = computed(() => {
        const item = this.details()?.item ?? this.item();
        return !item ? '' : item.kind === 'directory' ? $localize`Folder` : itemKind(item);
    });
    protected readonly folder = computed(() => {
        const rootName = this.config.config()?.rootName ?? $localize`The library`;
        return folderOf(this.details()?.details.path ?? '', rootName, false);
    });
    protected readonly media = computed(() => {
        const item = this.item() ?? this.details()?.item;
        return item
            ? joinParts([
                  formatResolution(item.width, item.height),
                  item.duration ? formatDuration(item.duration) : null,
              ])
            : '';
    });
    protected readonly versions = computed(() => {
        const count = this.details()?.versions;
        return count ? versionCount(count, false) : null;
    });
    protected readonly shares = computed(() => {
        const count = this.details()?.shares;
        return count ? sharesText(count) : null;
    });
    protected readonly previewSources = computed(() => {
        const item = this.item();
        return item && !this.config.place() ? this.previews.sources(item) : [];
    });
    protected readonly preview = linkedSignal({ source: this.previewSources, computation: () => 0 });
    protected readonly totals = linkedSignal<string | null, FolderTotals | 'loading' | null>({
        source: this.requestPath,
        computation: () => null,
    });
    protected readonly totalsText = computed(() => {
        const totals = this.totals();
        return totals === 'loading' ? totalsText(null) : totals ? totalsText(totals) : '';
    });

    protected readonly results = computed(() => resultsText(this.store.total()?.count ?? this.store.items().length));
    protected readonly selectionHolds = computed(() => {
        const target = this.target();
        return target.kind === 'many' ? selectionHolds(target.items) : '';
    });
    protected readonly selectionSize = computed(() => {
        const target = this.target();
        return target.kind === 'many' ? selectionSize(target.items) : '';
    });

    constructor() {
        effect((onCleanup) => {
            const path = this.requestPath();
            if (path === null) return;
            const request = new AbortController();
            const timer = setTimeout(() => void this.load(path, request.signal), SETTLE);
            onCleanup(() => {
                clearTimeout(timer);
                request.abort();
            });
        });
    }

    /** The description's section: the file has one (as the answer or this tab knows), or the session may write one. */
    protected showNote(note: FileNote | null | undefined): boolean {
        const file = this.item();
        if (!this.notes.isLibraryFile(file)) return false;
        const given = this.notes.known(file.path) === undefined && Boolean(note?.text);
        return given || this.notes.isDescribed(file) || this.notes.canDescribe(file);
    }

    protected size(bytes: number | null | undefined): string {
        return sizeText(bytes ?? null);
    }

    protected date(value: string | null | undefined): string {
        return formatDate(value);
    }

    protected properties(): void {
        const item = this.item() ?? this.details()?.item;
        if (item) void this.dialogs.properties()?.open(item);
    }

    protected openVersions(): void {
        const item = this.item() ?? this.details()?.item;
        if (item) this.dialogs.versions()?.open(item);
    }

    /** What the index knows the folder holds: asked on demand, as it counts the whole tree. */
    protected async countFolder(): Promise<void> {
        const path = this.requestPath();
        if (path === null) return;
        this.totals.set('loading');
        try {
            const totals = await this.api.folderTotals(path);
            if (this.requestPath() === path) this.totals.set(totals);
        } catch {
            if (this.requestPath() === path) this.totals.set({ indexed: false, files: 0, folders: 0, bytes: 0 });
        }
    }

    private async load(path: string, signal: AbortSignal): Promise<void> {
        try {
            const details = await this.api.fileDetails(path, signal);
            if (!signal.aborted) this.loaded.set({ path, details, error: null });
        } catch (error) {
            if (!signal.aborted) this.loaded.set({ path, details: null, error: (error as Error).message });
        }
    }
}
