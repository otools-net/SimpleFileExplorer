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
    output,
    signal,
    untracked,
    viewChild,
    ViewEncapsulation,
} from '@angular/core';
import { Router } from '@angular/router';
import { IconComponent } from '../../shared/icon.component';
import { ContextMenuDirective, MenuTarget } from '../../menus/context-menu';
import { FolderMenu } from '../folder-menu';
import { ListingStore } from '../listing.store';
import { TreeRow } from './folder-tree-rows';
import { treeKeyAction } from './folder-tree-keys';
import { FolderTree } from './folder-tree.service';

/** Lines drawn above and below those shown, so that a quick scroll doesn't show blanks. */
const OVERSCAN = 8;
/** Left room per level of folders, in pixels. */
const INDENT = 14;

/** A line drawn, and where it is among all the lines. */
interface ShownRow {
    readonly row: TreeRow;
    readonly index: number;
}

/**
 * The library's folders as a tree (agents/docs/features/folder-tree.md): a click on a folder lists it, its arrow
 * opens it; the folder listed is revealed and marked. Only the lines in view are drawn (thousands of sub-folders
 * scroll as smoothly as ten). The keys of `TREE_KEYS` once a folder has the focus. Folders take dropped items (a move,
 * a copy with Ctrl), as the listing's do (`ItemDrops`, `data-drop`).
 */
@Component({
    selector: 'sfe-folder-tree',
    imports: [IconComponent, ContextMenuDirective],
    changeDetection: ChangeDetectionStrategy.OnPush,
    // Global classes like every style of the app, but loaded with this component: not in the first download.
    encapsulation: ViewEncapsulation.None,
    styleUrl: '../../../styles/folder-tree.css',
    host: { class: 'folder-tree' },
    templateUrl: './folder-tree.component.html',
})
export class FolderTreeComponent {
    protected readonly tree = inject(FolderTree);
    protected readonly store = inject(ListingStore);
    private readonly folderMenu = inject(FolderMenu);
    private readonly router = inject(Router);
    private readonly injector = inject(Injector);
    private readonly destroyRef = inject(DestroyRef);

    /** Height of a line, in pixels (taller on phones, for fingers). */
    readonly rowHeight = input(28);
    /** A folder was opened from the tree (the phones' sheet closes). */
    readonly picked = output<string>();

    private readonly viewport = viewChild.required<ElementRef<HTMLElement>>('viewport');
    private readonly scrollTop = signal(0);
    /** Until measured (and in tests, which lay nothing out): enough for a sidebar's tree. */
    private readonly height = signal(600);
    /** The folder that takes the focus when tabbing into the tree. */
    protected readonly active = signal('');
    protected readonly label = $localize`Folders`;
    protected readonly indent = INDENT;

    protected readonly rows = this.tree.rows;
    /** The folder listed (not a search, nor a connection's): marked in the tree. */
    protected readonly current = computed(() => {
        const { path, q, c } = this.store.route();
        return q || c ? null : path;
    });
    protected readonly shown = computed<ShownRow[]>(() => {
        const rows = this.rows();
        const size = this.rowHeight();
        const first = Math.max(0, Math.floor(this.scrollTop() / size) - OVERSCAN);
        const last = Math.min(rows.length, Math.ceil((this.scrollTop() + this.height()) / size) + OVERSCAN);
        return rows.slice(first, last).map((row, offset) => ({ row, index: first + offset }));
    });

    constructor() {
        this.tree.sync();
        this.followTheListing();
        this.loadMoreInView();
        afterNextRender(() => this.measure());
    }

    protected key(shown: ShownRow): string {
        return shown.row.kind === 'folder' ? shown.row.node.path : `more:${shown.row.parent}`;
    }

    /** The menu of a folder of the tree: that of a link to it, while the library is listed. */
    protected menuOf(path: string): MenuTarget | null {
        return this.store.route().c ? null : this.folderMenu.linkTarget(path);
    }

    protected href(path: string): string {
        return this.store.pageUrl(this.store.libraryParams(path));
    }

    protected toggleTitle(row: TreeRow): string {
        return row.kind === 'folder' && row.expanded
            ? $localize`Close this folder in the tree.`
            : $localize`Show the folders in this folder.`;
    }

    /**
     * A click on a folder lists it (a folder the session only passes through opens in the tree instead); with Ctrl,
     * Shift or the middle button the browser opens the link as usual.
     */
    protected open(event: MouseEvent, path: string): void {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        this.active.set(path);
        this.show(path);
    }

    protected onScroll(): void {
        this.scrollTop.set(this.viewport().nativeElement.scrollTop);
    }

    protected onKeydown(event: KeyboardEvent): void {
        const rows = this.rows();
        const index = rows.findIndex((row) => row.kind === 'folder' && row.node.path === this.active());
        const action = treeKeyAction(event, rows, Math.max(index, 0));
        if (!action) return;
        event.preventDefault();
        // The listing's own keys (arrows, Enter) must not act too.
        event.stopPropagation();
        if (action.kind === 'focus') this.focusRow(action.index);
        else if (action.kind === 'expand') void this.tree.expand(action.path);
        else if (action.kind === 'collapse') this.tree.collapse(action.path);
        else this.show(action.path);
    }

    /** Lists the folder `path`, or opens it in the tree when the session only passes through it. */
    private show(path: string): void {
        if (this.store.passesThrough(path)) {
            this.tree.toggle(path);
            return;
        }
        void this.router.navigate(['/'], { queryParams: this.store.libraryParams(path) });
        this.picked.emit(path);
    }

    /** The line at `index` gets the focus, scrolled into view and drawn first. */
    private focusRow(index: number): void {
        const row = this.rows()[index];
        if (row?.kind !== 'folder') return;
        this.active.set(row.node.path);
        this.scrollToRow(index);
        afterNextRender(() => this.rowElement(row.node.path)?.focus(), { injector: this.injector });
    }

    private rowElement(path: string): HTMLElement | null {
        return this.viewport().nativeElement.querySelector<HTMLElement>(`[data-tree="${CSS.escape(path)}"]`);
    }

    /** Scrolls the tree so that the line at `index` is in view (to the middle when it was far). */
    private scrollToRow(index: number): void {
        const element = this.viewport().nativeElement;
        const size = this.rowHeight();
        const top = index * size;
        if (top >= element.scrollTop && top + size <= element.scrollTop + element.clientHeight) return;
        element.scrollTop = Math.max(0, top - element.clientHeight / 2);
        this.scrollTop.set(element.scrollTop);
    }

    /** The folder listed is revealed (its parents opened) and scrolled into view; it takes the tab focus. */
    private followTheListing(): void {
        effect(() => {
            const current = this.current();
            if (current === null) return;
            untracked(() => {
                this.active.set(current);
                void this.tree.reveal(current).then(() => {
                    const index = this.rows().findIndex((row) => row.kind === 'folder' && row.node.path === current);
                    if (index >= 0 && this.current() === current) this.scrollToRow(index);
                });
            });
        });
    }

    /** The line of a folder's next page came into view: that page is read. */
    private loadMoreInView(): void {
        effect(() => {
            const waiting = this.shown().filter(({ row }) => row.kind === 'more' && !row.loading);
            untracked(() => waiting.forEach(({ row }) => row.kind === 'more' && void this.tree.more(row.parent)));
        });
    }

    /** Follows the height of the tree's box (the window resized, the sidebar's sections folded). */
    private measure(): void {
        const element = this.viewport().nativeElement;
        const follow = () => {
            if (element.clientHeight) this.height.set(element.clientHeight);
        };
        follow();
        if (typeof ResizeObserver === 'undefined') return;
        const observer = new ResizeObserver(follow);
        observer.observe(element);
        this.destroyRef.onDestroy(() => observer.disconnect());
    }
}
