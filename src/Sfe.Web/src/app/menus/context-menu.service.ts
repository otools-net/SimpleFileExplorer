import { GLOBAL_KEYS } from '../keys/global-keys';
import { pressed } from '../keys/key-binding';
import { inject, Injectable, signal } from '@angular/core';
import { copyText } from '../core/copy-path.service';
import { ToastService } from '../core/feedback/toast.service';
import { fromTouch, isTextField, keepsBrowserMenu, linkAt } from './browser-menu';
import { MenuTarget, OpenMenu } from './menu-target';
import { linkMenu, pageMenu } from './page-menus';
import { TouchHold } from './touch-hold';

/** How long after the ContextMenu key or Shift+F10 the browser's own `contextmenu` event of that key is swallowed. */
const keyboardEcho = 800;

/**
 * Every right click of the app goes through here: the menu of what was clicked (an element using `useContextMenu`
 * or `[sfeContextMenu]`), else the page's own (`page`). The browser's own menu stays with Shift, in text fields and
 * on selected text (`keepsBrowserMenu`), and where there's no menu to show.
 */
@Injectable({ providedIn: 'root' })
export class ContextMenu {
    private readonly toasts = inject(ToastService);

    /**
     * The open menu: its target, where, what opened it (focus goes back there), and whether a finger did (`touch`: the
     * focus stays where it is, nothing to move between entries with).
     */
    readonly open = signal<OpenMenu | null>(null);
    /** The menu of the page shown, for a right click on nothing with a menu of its own; set by the page. */
    readonly page = signal<MenuTarget | null>(null);
    private readonly elements = new WeakMap<Element, () => MenuTarget | null>();
    private keyboardAt = -Infinity;
    /** Long presses on a touch screen, opening the menus of the elements that have one. */
    private readonly hold = new TouchHold((element) => this.targetOf(element)[0] !== null);

    /** `element` has the menu of `target` (for the keyboard: the focused element's menu). */
    register(element: Element, target: () => MenuTarget | null): void {
        this.elements.set(element, target);
        // iOS: no link preview or text callout on a long press there: the hold opens the app's menu (`TouchHold`).
        element.setAttribute('data-menu-target', '');
    }

    /**
     * A right click on `element`, whose menu is `target`'s: shown at the pointer. Nothing when an element inside it
     * already showed its own, or the browser's menu is kept (Shift, text, nothing to offer). A long press on a touch
     * screen does the target's `touch` instead, when it has one (listed items: selected, as phone file managers do).
     */
    fromEvent(
        event: MouseEvent,
        target: MenuTarget | null,
        element: HTMLElement | null = event.currentTarget as HTMLElement | null,
    ): void {
        if (event.defaultPrevented) return;
        if (this.keyboardEcho()) {
            event.preventDefault();
            return;
        }
        if (!target || keepsBrowserMenu(event) || target.entries().length === 0) return;
        event.preventDefault();
        if (target.touch && fromTouch(event)) {
            target.touch();
            navigator.vibrate?.(15);
            return;
        }
        this.show(target, event.clientX, event.clientY, element);
    }

    /**
     * A right click nothing handled: a link's menu (open it, in a new tab, copy its address), else the page's. Where
     * no page menu fits (a dialog, an area marked `data-context-menu="none"`: the folder picker), no menu at all; the
     * browser's still comes with Shift and in text fields. An area marked `data-context-menu="own"` (the viewer's
     * readers and editors) keeps its own right click, or the browser's.
     */
    fromPage(event: MouseEvent): void {
        if (event.defaultPrevented) return;
        const area = event.target instanceof Element ? event.target.closest('[data-context-menu], dialog') : null;
        if (area?.getAttribute('data-context-menu') === 'own') return;
        const link = linkAt(event.target, 'a[href]');
        if (!link && area) {
            if (this.keyboardEcho() || !keepsBrowserMenu(event)) event.preventDefault();
            return;
        }
        this.fromEvent(event, link ? this.linkTarget(link) : this.page(), link);
    }

    /** The menu of a link: open it (as a click on it does), in a new tab, or copy its address. */
    linkTarget(link: HTMLAnchorElement): MenuTarget {
        return linkMenu(link, (href) => void this.copyLink(href));
    }

    /** A page's own menu, for pages with nothing else to offer (the administration): back, reload, its address. */
    pageTarget(name: string): MenuTarget {
        return pageMenu(name, (href) => void this.copyLink(href));
    }

    /** The ContextMenu key or Shift+F10: the menu of the focused element (or of the page), under it. */
    fromKey(event: KeyboardEvent): void {
        if (!pressed(event, GLOBAL_KEYS.menu)) return;
        const focused =
            document.activeElement instanceof HTMLElement && document.activeElement !== document.body
                ? document.activeElement
                : null;
        if (focused && isTextField(focused)) return;
        const [element, target] = this.targetOf(focused);
        if (!target || target.entries().length === 0) return;
        event.preventDefault();
        this.keyboardAt = performance.now();
        const box = element?.getBoundingClientRect();
        this.show(
            target,
            box ? box.left : window.innerWidth / 2,
            box ? box.bottom + 4 : window.innerHeight / 3,
            element ?? focused,
            { touch: false },
        );
    }

    /** Opens the menu of `target` under `trigger` (a ⋮ button). */
    showAt(target: MenuTarget, trigger: HTMLElement): void {
        const box = trigger.getBoundingClientRect();
        this.show(target, box.left, box.bottom + 4, trigger, { button: true });
    }

    /** The ⋮ button of `target`: opens its menu, or closes it when it's the one open. */
    toggle(target: MenuTarget, trigger: HTMLElement): void {
        if (this.open()?.target.key === target.key) this.close();
        else this.showAt(target, trigger);
    }

    close(): void {
        this.open.set(null);
    }

    /** Closes the menu if it is the one of `key` (what opened it is going away). */
    closeIf(key: string): void {
        if (this.open()?.target.key === key) this.close();
    }

    private async copyLink(href: string): Promise<void> {
        try {
            await copyText(href);
            this.toasts.show($localize`Link copied.`);
        } catch {
            this.toasts.show($localize`Could not copy the link.`, { level: 'error' });
        }
    }

    private show(
        target: MenuTarget,
        x: number,
        y: number,
        trigger: HTMLElement | null,
        { touch = this.hold.lastPointer === 'touch', button = false } = {},
    ): void {
        this.open.set({ target, x, y, trigger, touch, button });
    }

    /** The nearest element around `element` with a menu, and that menu; else a link's menu, else the page's. */
    private targetOf(element: HTMLElement | null): [HTMLElement | null, MenuTarget | null] {
        for (let node: HTMLElement | null = element; node; node = node.parentElement) {
            const target = this.elements.get(node)?.();
            if (target) return [node, target];
        }
        const link = linkAt(element, 'a[href]');
        return link ? [link, this.linkTarget(link)] : [null, this.page()];
    }

    /** The browser's own `contextmenu` event following the key that already opened the menu. */
    private keyboardEcho(): boolean {
        return performance.now() - this.keyboardAt < keyboardEcho;
    }
}
