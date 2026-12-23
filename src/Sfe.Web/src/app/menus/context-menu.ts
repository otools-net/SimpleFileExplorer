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
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { NavigationStart, Router } from '@angular/router';
import { IconComponent } from '../shared/icon.component';
import { ContextMenu } from './context-menu.service';
import { isSheet, MenuCloseWatcher, openDialog, showLayer } from './menu-layer';
import { MenuEntry } from './menu-target';

// What the app imports from here: the menu service, its targets, the directive and the browser's own menu's rules.
export { fromTouch, isTextField, keepsBrowserMenu } from './browser-menu';
export { ContextMenuDirective, useContextMenu, usePageMenu } from './context-menu.directive';
export { ContextMenu } from './context-menu.service';
export type { MenuEntry, MenuTarget, MenuTargetKind } from './menu-target';

/** The group of the entries shown as a row of buttons at the top of the menu (`MenuEntry.group`). */
export const QUICK_GROUP = 'quick';

/** A quick entry's name under its icon: "Rename…" is "Rename" there, the dialog it opens is no surprise. */
export function quickLabel(entry: MenuEntry): string {
    return entry.label.replace(/…$/, '');
}

/** How long the page's scrolling after a resize still belongs to it (the page laid out again for the new size). */
const RESIZE_SCROLL_MS = 500;

/**
 * The open context menu (one for the app, in the root component), kept inside the window, closed by a click
 * elsewhere, Esc, scrolling or navigating; a sheet at the bottom on phones. It also takes the right clicks nothing
 * else handled (the page's menu) and the ContextMenu key.
 */
@Component({
    selector: 'sfe-context-menu',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        '(document:pointerdown)': 'outside($event)',
        '(document:contextmenu)': 'menu.fromPage($event)',
        '(document:keydown)': 'menu.fromKey($event)',
        '(window:scroll)': 'onScroll()',
        '(window:resize)': 'onResize()',
    },
    templateUrl: './context-menu.html',
})
export class ContextMenuComponent {
    protected readonly menu = inject(ContextMenu);
    private readonly injector = inject(Injector);

    private readonly box = viewChild<ElementRef<HTMLElement>>('box');
    private readonly layer = viewChild<ElementRef<HTMLElement>>('layer');
    private readonly backdrop = viewChild<ElementRef<HTMLElement>>('backdrop');

    /** The browser has popovers (the top layer); without them (jsdom) the layer stays in the page, and focusable. */
    protected readonly popovers = typeof HTMLElement.prototype.showPopover === 'function';
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    /** Where the menu lives when no modal dialog is open (the root component). */
    private home: Node | null = null;
    /** The submenus opened, the last one shown in the menu's place (Organise ▸ Rating ▸); Back goes up one. */
    private readonly submenus = signal<MenuEntry[][]>([]);
    /** The submenu shown in the menu's place, if any. */
    protected readonly submenu = computed(() => this.submenus().at(-1) ?? null);
    /** Where the menu shows: at the pointer, moved back inside the window once its size is known. */
    protected readonly position = signal({ x: 0, y: 0 });
    /** Android's Back (and Esc) closes the open menu instead of leaving the page. */
    private readonly watcher = new MenuCloseWatcher(() => this.menu.close());
    /** When the window last changed size (`onScroll`). */
    private resizedAt = -Infinity;

    protected readonly entries = computed(() => {
        const open = this.menu.open();
        return this.submenu() ?? (open ? open.target.entries() : []);
    });
    /**
     * The entries of group `quick` (an item's Cut, Copy, Rename, Share, Delete): a row of buttons at the top of the
     * menu, an icon over a short name, so the most used actions are one click away and the list below stays short.
     */
    protected readonly quick = computed(() => this.entries().filter((entry) => entry.group === QUICK_GROUP));
    /** The entries listed under the quick row. */
    protected readonly listed = computed(() => this.entries().filter((entry) => entry.group !== QUICK_GROUP));
    protected readonly quickLabel = quickLabel;
    protected readonly label = computed(() => $localize`Actions for “${this.menu.open()?.target.name ?? ''}:name:”`);

    constructor() {
        effect(() => {
            const open = this.menu.open();
            untracked(() => this.submenus.set([]));
            this.home ??= this.host.parentNode;
            // Inside the modal dialog the menu belongs to (the rest of the page is inert while one is open), else home.
            const parent = open ? (openDialog(open.trigger) ?? this.home) : this.home;
            if (parent && this.host.parentNode !== parent) parent.appendChild(this.host);
            untracked(() => this.watcher.watch(!!open));
            if (!open) return;
            untracked(() => this.position.set({ x: open.x, y: open.y }));
            afterNextRender(
                () => {
                    showLayer(this.layer()?.nativeElement);
                    // A phone's sheet is placed by its CSS (phone-sheets.css): measuring it forced a layout of the menu
                    // inside this frame (~50 ms of a phone's opening it, e2e menu-profile.spec.ts) for a position it
                    // doesn't use.
                    if (!isSheet()) this.place(open.x, open.y);
                    // A finger has no keys to move between the entries: the focus stays (no ring, no work); keys and
                    // mouse get it.
                    if (!open.touch) this.focusFirst();
                },
                { injector: this.injector },
            );
        });
        const navigations = inject(Router, { optional: true })?.events.subscribe((event) => {
            if (event instanceof NavigationStart) this.menu.close();
        });
        // Esc closes the menu wherever the focus is: one a finger opened leaves it outside (a tablet's keyboard).
        // Caught before a dialog's own Esc, which would close the viewer under the menu.
        const escape = (event: KeyboardEvent) => {
            if (event.key !== 'Escape' || !this.menu.open() || this.box()?.nativeElement.contains(event.target as Node))
                return;
            event.preventDefault();
            event.stopPropagation();
            this.menu.close();
        };
        document.addEventListener('keydown', escape, true);
        inject(DestroyRef).onDestroy(() => {
            document.removeEventListener('keydown', escape, true);
            navigations?.unsubscribe();
            this.menu.close();
            this.watcher.watch(false);
        });
    }

    protected run(entry: MenuEntry): void {
        // Still focusable (the arrows go through it), but does nothing, as its disabled button.
        if (entry.disabled) return;
        if (entry.submenu) {
            const entries = entry.submenu();
            this.submenus.update((open) => [...open, entries]);
            afterNextRender(() => this.focusFirst(), { injector: this.injector });
            return;
        }
        this.menu.close();
        entry.run?.();
    }

    /** A link entry: the browser follows it; the menu closes. */
    protected followed(entry: MenuEntry): void {
        this.menu.close();
        entry.run?.();
    }

    protected back(): void {
        this.submenus.update((open) => open.slice(0, -1));
        afterNextRender(() => this.focusFirst(), { injector: this.injector });
    }

    /**
     * A menu at the pointer would be left behind by the page; a phone sheet stays at the bottom, the page frozen behind
     * it. The scroll a resize makes (a turned phone's page laid out again) is part of the resize.
     */
    protected onScroll(): void {
        if (isSheet()) return;
        if (performance.now() - this.resizedAt < RESIZE_SCROLL_MS) this.onResize();
        else this.menu.close();
    }

    /**
     * A sheet is laid out by its CSS: it stays through any resize (a phone's address bar coming back, the phone
     * turned). A menu at the pointer: a finger's is placed again under what opened it (turned from a sheet to a
     * popup); one of the mouse closes, as the window it was placed in changed.
     */
    protected onResize(): void {
        this.resizedAt = performance.now();
        const open = this.menu.open();
        if (!open || isSheet()) return;
        const trigger = open.touch && open.trigger?.isConnected ? open.trigger.getBoundingClientRect() : null;
        if (trigger) this.place(trigger.left, trigger.bottom + 4);
        else this.menu.close();
    }

    protected outside(event: PointerEvent): void {
        const open = this.menu.open();
        const target = event.target as Node;
        // The ⋮ button that opened it closes it itself (a toggle); an element right-clicked (a tile, the viewer's
        // stage) is no button: a press there closes it. The sheet's backdrop on its click: closed at the press, the
        // tap's click would land on what is under it.
        if (
            open &&
            !this.box()?.nativeElement.contains(target) &&
            !(open.button && open.trigger?.contains(target)) &&
            target !== this.backdrop()?.nativeElement
        )
            this.menu.close();
    }

    /**
     * Arrows move between the entries (Right opens a submenu, Left goes back); Esc closes and goes back to what opened
     * the menu.
     */
    protected keydown(event: KeyboardEvent): void {
        const entries = [...(this.box()?.nativeElement.querySelectorAll<HTMLElement>('.item-menu-entry') ?? [])];
        const index = entries.indexOf(document.activeElement as HTMLElement);
        // The menu's keys stay in it (a dialog it is in has keys of its own: the viewer's arrows, Esc).
        if (['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Escape'].includes(event.key)) event.stopPropagation();
        const row = entries.filter((entry) => entry.classList.contains('item-menu-quick'));
        const inRow = row.indexOf(document.activeElement as HTMLElement);
        if (inRow >= 0 && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
            // The quick row: Left and Right move along it.
            event.preventDefault();
            const step = event.key === 'ArrowRight' ? 1 : -1;
            row[(inRow + step + row.length) % row.length]?.focus();
        } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
            event.preventDefault();
            const step = event.key === 'ArrowDown' ? 1 : -1;
            entries[(index + step + entries.length) % entries.length]?.focus();
        } else if (event.key === 'ArrowRight' && entries[index]?.getAttribute('aria-haspopup')) {
            event.preventDefault();
            entries[index].click();
        } else if (event.key === 'ArrowLeft' && this.submenu()) {
            event.preventDefault();
            this.back();
        } else if (event.key === 'Escape' || event.key === 'Tab') {
            event.preventDefault();
            event.stopPropagation();
            const trigger = this.menu.open()?.trigger;
            this.menu.close();
            trigger?.focus();
        }
    }

    private place(x: number, y: number): void {
        const box = this.box()?.nativeElement;
        if (!box) return;
        const width = box.offsetWidth;
        const height = box.offsetHeight;
        // Below the point, else above it; always inside the window (a turned phone can leave the button off screen).
        const top = y + height > window.innerHeight - 4 ? y - height : y;
        this.position.set({
            x: Math.max(4, Math.min(x, window.innerWidth - width - 4)),
            y: Math.max(4, Math.min(top, window.innerHeight - height - 4)),
        });
    }

    private focusFirst(): void {
        this.box()?.nativeElement.querySelector<HTMLElement>('.item-menu-entry')?.focus({ preventScroll: true });
    }
}
