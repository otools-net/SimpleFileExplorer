import { NgComponentOutlet } from '@angular/common';
import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    Injector,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { Api } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { formatDate, formatSize } from '../../core/format';
import { ArchiveItem } from '../../core/models/archive.models';
import { LibraryItem } from '../../core/models/models';
import { Rights } from '../../core/rights';
import { ToastService } from '../../core/feedback/toast.service';
import { Dialogs } from '../../library/dialogs.service';
import { ContextMenuDirective, MenuEntry, MenuTarget } from '../../menus/context-menu';
import { OverflowItemDirective, OverflowMoreComponent, OverflowRowDirective } from '../../menus/overflow-row';
import { AudioPlayerComponent } from '../../player/audio-player.component';
import { VideoPlayerComponent } from '../../player/video-player.component';
import { IconComponent } from '../../shared/icon.component';
import { FILE_VIEW_HOST, FileFormat } from '../formats';
import { VirtualRows } from '../virtual-rows';
import { ArchivePasswordComponent } from './archive-password.component';
import { archiveTexts, entryHint, entrySize, entrySizeHint, folderCounts, foundStatus } from './archive-texts';
import { entryIcon, entryPath, entryUrl, entryWhere } from './archive-entries';
import { ArchiveFind } from './archive-find';
import { downloadEntry, extractEntry, newTabEntry, rowMenuEntries, rowMenuTarget, stepEntry } from './archive-menus';
import { ArchiveEntryViewer } from './archive-entry-viewer';
import { extractEntryChoice, extractFolderChoice } from './archive-extract';
import { ArchiveFolders } from './archive-folders';
import { tryPassword } from './archive-reading';

/** Rows left below the screen when the next page is asked for. */
const AHEAD = 60;
const ROW_HEIGHT = 32;

/**
 * An archive (zip, 7z, rar, tar), explored without being unpacked (agents/docs/features/archive-reading.md): a folder
 * at a time from the server's catalog of it, its rows drawn only where they show (`VirtualRows`) and loaded in pages
 * as they scroll in, however many the folder holds; the way to the folder collapsed when deep. Files open in a tab
 * (what the browser shows safely) or download, with the right to download.
 */
@Component({
    selector: 'sfe-archive-view',
    imports: [
        NgComponentOutlet,
        ArchivePasswordComponent,
        VideoPlayerComponent,
        AudioPlayerComponent,
        IconComponent,
        ContextMenuDirective,
        OverflowRowDirective,
        OverflowItemDirective,
        OverflowMoreComponent,
    ],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view archive-view',
        'data-owns-keys': '',
        '(keydown)': 'onKeydown($event)',
    },
    templateUrl: './archive-view.component.html',
})
export class ArchiveViewComponent {
    private readonly api = inject(Api);
    private readonly host = inject(FILE_VIEW_HOST);
    protected readonly config = inject(ConfigService);
    private readonly toasts = inject(ToastService);
    private readonly dialogs = inject(Dialogs);
    private readonly injector = inject(Injector);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat>();
    private readonly scroller = viewChild.required<ElementRef<HTMLElement>>('scroller');
    private readonly findBox = viewChild<ElementRef<HTMLInputElement>>('find');
    private readonly entryView = viewChild<ElementRef<HTMLElement>>('entryView');

    private readonly folders = new ArchiveFolders({
        api: this.api,
        toasts: this.toasts,
        archivePath: () => this.item().path,
        unlock: () => this.unlock(),
        listed: (needsPassword) => {
            if (needsPassword) this.asking.set(true);
            this.selected.set(-1);
            this.scroller().nativeElement.scrollTop = 0;
        },
    });
    protected readonly state = this.folders.state;
    protected readonly read = this.folders.read;
    protected readonly message = this.folders.message;
    protected readonly shown = this.folders.shown;
    private readonly find = new ArchiveFind({
        api: this.api,
        toasts: this.toasts,
        archivePath: () => this.item().path,
        unlock: () => this.unlock(),
        folderShown: () => this.shown()?.listing.folder.id ?? null,
        started: () => {
            this.selected.set(-1);
            this.scroller().nativeElement.scrollTop = 0;
        },
        stopped: () => this.selected.set(-1),
    });
    /** A search of the whole archive by name, while one is typed: its results replace the folder's rows. */
    protected readonly found = this.find.found;
    /** Find looks only right inside the folder shown (else in the whole archive). */
    protected readonly findHere = this.find.here;
    protected readonly selected = signal(-1);
    protected readonly rowHeight = ROW_HEIGHT;
    protected readonly virtual = new VirtualRows(() => this.scroller()?.nativeElement ?? null, ROW_HEIGHT);
    protected readonly texts = archiveTexts;

    private readonly viewer = new ArchiveEntryViewer({
        api: this.api,
        toasts: this.toasts,
        injector: this.injector,
        fileHost: this.host,
        archivePath: () => this.item().path,
        unlock: () => this.unlock(),
        canDownload: () => this.canDownload(),
        rows: () => this.rows(),
        pathIn: (entry) => entryPath(entry, this.found() !== null, this.shown()?.listing.path ?? null),
        url: (entry, download) => this.entryUrl(entry, download),
        entryView: () => this.entryView()?.nativeElement,
        select: (index) => this.selected.set(index),
        backToList: (index) => {
            this.selected.set(index);
            this.virtual.scrollTo(index);
            this.scroller().nativeElement.focus({ preventScroll: true });
        },
    });
    /** An entry shown in place of the list (Back: the list as it was). */
    protected readonly viewing = this.viewer.viewing;
    /** The video or audio shown can't be played: its download is offered. */
    protected readonly cannotPlay = this.viewer.cannotPlay;

    /** The unlock the password given answered: kept by this view only (never the password), sent with its requests. */
    protected readonly unlock = signal<string | null>(null);
    /** The password form shows: the list is encrypted, or a protected file was asked for. */
    protected readonly asking = signal(false);
    protected readonly unlocking = signal(false);
    protected readonly showPassword = signal(false);
    protected readonly passwordMessage = signal<string | null>(null);

    protected readonly foundStatus = foundStatus;

    protected readonly iconOf = entryIcon;
    protected readonly titleOf = entryHint;
    protected readonly sizeOf = entrySize;
    protected readonly sizeTitle = entrySizeHint;
    protected readonly countsOf = folderCounts;

    protected readonly bytes = formatSize;
    protected readonly date = formatDate;

    protected readonly rows = computed(() => this.found()?.rows ?? this.shown()?.rows ?? []);

    /** The folder's rows in all (folders and entries right inside it), loaded or not. */
    protected readonly count = computed(() => {
        const found = this.found();
        if (found) return found.rows.length;
        const folder = this.shown()?.listing.folder;
        return folder ? (folder.folders ?? 0) + (folder.files ?? 0) : 0;
    });

    /** The folder above: from the trail (its last crumb is this folder); the root has none. */
    protected readonly parent = computed<number | null | undefined>(() => {
        const trail = this.shown()?.listing.trail;
        if (!trail || trail.last.length === 0) return undefined;
        return trail.last.length >= 2 ? trail.last[trail.last.length - 2].id : null;
    });

    protected readonly canDownload = computed(() => this.host.can(Rights.download));
    /** Extract… is offered: the right (to view, download and extract), and the dialog of the listing page. */
    protected readonly canExtract = computed(
        () =>
            this.canDownload() &&
            this.host.can(Rights.viewFiles) &&
            this.config.can(Rights.extractFiles) &&
            Boolean(this.dialogs.extract()),
    );
    protected readonly extractTitle = computed(() => archiveTexts.extractHint(this.parent() === undefined));
    protected readonly archiveDownload = computed(() =>
        this.canDownload() ? (this.config.urls()?.download(this.item().path) ?? null) : null,
    );

    constructor() {
        afterNextRender(() => this.virtual.mount());
        inject(DestroyRef).onDestroy(() => {
            this.folders.destroy();
            this.endFind();
            this.virtual.destroy();
        });
        effect(() => {
            this.item();
            untracked(() => {
                // Another archive: the password given for this one isn't sent with it.
                this.unlock.set(null);
                this.asking.set(false);
                this.passwordMessage.set(null);
                this.viewing.set(null);
                this.endFind();
                void this.folders.open({});
            });
        });
        effect(() => this.virtual.setCount(this.count()));
        // More rows as they scroll in: the next page when the last rows drawn near the end of those loaded.
        effect(() => {
            const items = this.virtual.items();
            const last = items.length > 0 ? items[items.length - 1].index : null;
            if (this.found()) this.find.moreIfNear(last, AHEAD);
            else this.folders.moreIfNear(last, AHEAD);
        });
    }

    /** Typed in Find: the search starts after a pause; fewer than two characters, the folder again. */
    protected readonly findTyped = (text: string): void => this.find.typed(text);
    /** This folder only, or the whole archive: what is typed is looked for again at once. */
    protected readonly toggleFindHere = (text: string): void => this.find.toggleHere(text);
    protected readonly extractEntry = (): MenuEntry => extractEntry(this.extractTitle(), () => this.extractShown());
    /** Back to the document whose link opened it, else to the list as it was, the entry's row selected. */
    protected readonly closeEntry = (): void => this.viewer.close();
    /** The row of the next entry shown in place, before (-1) or after (1) the one shown; null at an end. */
    protected readonly neighbour = (direction: -1 | 1): number | null => this.viewer.neighbour(direction);
    protected readonly step = (direction: -1 | 1): void => this.viewer.step(direction);
    protected readonly previousEntry = (): MenuEntry => stepEntry(-1, this.viewer);
    protected readonly nextEntry = (): MenuEntry => stepEntry(1, this.viewer);
    // Offered only with an entry shown (the template's `viewing()` block).
    protected readonly newTabEntry = (): MenuEntry => newTabEntry(this.shownUrl(false));
    protected readonly downloadEntry = (): MenuEntry => downloadEntry(this.shownUrl(true));

    protected enter(folder: number | null): void {
        this.viewing.set(null);
        this.endFind();
        void this.folders.open({ folder });
    }

    /** Back to the folder: the search stops and its box is emptied. */
    protected endFind(): void {
        const box = this.findBox()?.nativeElement;
        if (box) box.value = '';
        this.find.stop();
    }

    /** A result's folder, opened (by its id: a deep one's path is shortened): the search ends. */
    protected showWhere(entry: ArchiveItem): void {
        this.endFind();
        void this.folders.open(
            entry.in != null ? { folder: entry.in } : entry.where ? { at: entry.where } : { folder: null },
        );
    }

    /** A result's folder, short: deep down, its last two folders ("…/Day 2/Notes"); the title has it whole. */
    protected whereOf(entry: ArchiveItem): string {
        return entryWhere(entry, this.item().name);
    }

    protected goUp(): void {
        const parent = this.parent();
        if (parent !== undefined) this.enter(parent);
    }

    protected goToPath(path: string): void {
        this.endFind();
        void this.folders.open({ at: path.trim().replace(/^\/+|\/+$/g, '') });
    }

    protected select(index: number): void {
        this.selected.set(index);
    }

    protected activate(entry: ArchiveItem, index = this.rows().indexOf(entry)): void {
        if (entry.kind === 'folder') this.enter(entry.id);
        else if (entry.kind === 'file' && this.canDownload() && entry.encrypted && !this.unlock())
            this.asking.set(true);
        else if (this.inPlace(entry)) void this.viewer.show(entry, index);
        else if (entry.kind === 'file' && this.canDownload())
            window.open(this.entryUrl(entry, false), '_blank', 'noopener');
    }

    /**
     * A file's name clicked: shown in place when it can be; a new tab with Ctrl, Shift or the middle button, or for the
     * rest.
     */
    protected openFromLink(event: MouseEvent, entry: ArchiveItem, index: number): void {
        event.stopPropagation();
        if (
            event.button !== 0 ||
            event.ctrlKey ||
            event.metaKey ||
            event.shiftKey ||
            event.altKey ||
            !this.inPlace(entry)
        )
            return;
        event.preventDefault();
        this.select(index);
        void this.viewer.show(entry, index);
    }

    protected inPlace(entry: ArchiveItem): boolean {
        return this.viewer.placeOf(entry) !== null;
    }

    /** Tries `password` on the archive; once it opens, the folder shown is asked again with the unlock. */
    protected async unlockWith(password: string): Promise<void> {
        if (!password || this.unlocking()) return;
        this.unlocking.set(true);
        this.passwordMessage.set(null);
        try {
            const answer = await tryPassword(this.api, this.item().path, password);
            if ('problem' in answer) {
                this.passwordMessage.set(answer.problem);
                return;
            }
            this.unlock.set(answer.unlock);
            this.asking.set(false);
            await this.folders.open({
                folder: this.shown()?.listing.needsPassword ? null : (this.shown()?.listing.folder.id ?? null),
            });
        } finally {
            this.unlocking.set(false);
        }
    }

    protected onKeydown(event: KeyboardEvent): void {
        if (this.viewing()) {
            this.viewer.onKeydown(event);
            return;
        }
        if ((event.target as HTMLElement).closest('input')) return;
        const rows = this.rows();
        if (event.key === 'Backspace' && this.parent() !== undefined) {
            event.preventDefault();
            this.goUp();
        } else if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && rows.length > 0) {
            event.preventDefault();
            const next = Math.max(0, Math.min(rows.length - 1, this.selected() + (event.key === 'ArrowDown' ? 1 : -1)));
            this.selected.set(next);
            this.virtual.scrollTo(next);
        } else if (event.key === 'Enter' && rows[this.selected()]) {
            event.preventDefault();
            this.activate(rows[this.selected()]);
        }
    }

    /**
     * The address of an entry's data: inline in a tab for what the browser shows safely, else (or `download`) a
     * download.
     */
    protected entryUrl(entry: ArchiveItem, download: boolean): string {
        return entryUrl(this.item().path, entry, download, this.unlock());
    }

    /** Extract…: the folder shown (the whole archive at its top), into a folder of the library picked in the dialog. */
    protected extractShown(): void {
        const listing = this.shown()?.listing;
        if (!listing) return;
        const top = this.parent() === undefined;
        this.dialogs.extract()?.open(extractFolderChoice(this.item(), top ? null : listing.folder, this.unlock()));
    }

    protected menuOf(entry: ArchiveItem): MenuTarget | null {
        const entries = rowMenuEntries(entry, {
            inPlace: (row) => this.inPlace(row),
            canFetch: (row) => this.canDownload() && (!row.encrypted || Boolean(this.unlock())),
            canExtract: () => this.canExtract(),
            url: (row, download) => this.entryUrl(row, download),
            enter: (folder) => this.enter(folder),
            activate: (row) => this.activate(row),
            extractOne: (row) => this.extractOne(row),
        });
        return entries.length ? rowMenuTarget(this.item().path, entry, entries) : null;
    }

    private shownUrl(download: boolean): string {
        const shown = this.viewing();
        return shown ? this.entryUrl(shown.entry, download) : '';
    }

    /** Extract…: one entry (a folder with what it holds, or a file). */
    private extractOne(entry: ArchiveItem): void {
        this.dialogs.extract()?.open(extractEntryChoice(this.item(), entry, this.unlock()));
    }
}
