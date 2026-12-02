/**
 * Puts the menu's layer in the top layer; browsers without the popover API (and jsdom) keep it in place, above the page
 * by its z-index.
 */
export function showLayer(layer: HTMLElement | undefined): void {
    try {
        if (layer && typeof layer.showPopover === 'function' && !layer.matches(':popover-open')) layer.showPopover();
    } catch {
        // no popovers here
    }
}

/**
 * The open modal dialog `trigger` is in, else the last one opened (the viewer, a sheet, the picture editor); null when
 * none.
 */
export function openDialog(trigger: HTMLElement | null): HTMLDialogElement | null {
    const own = trigger?.closest<HTMLDialogElement>('dialog[open]');
    if (own) return own;
    const modal = [...document.querySelectorAll<HTMLDialogElement>('dialog[open]')].filter((dialog) => {
        try {
            return dialog.matches(':modal');
        } catch {
            return false; // no :modal (jsdom)
        }
    });
    return modal.at(-1) ?? null;
}

/** The menu shows as a sheet at the bottom (phone-sheets.css), not at the pointer. */
export function isSheet(): boolean {
    return typeof matchMedia === 'function' && matchMedia('(max-width: 640px)').matches;
}

/** The browser's `CloseWatcher` (Chromium 120+; not yet in TypeScript's DOM types). */
interface CloseWatcherLike {
    onclose: (() => void) | null;
    destroy(): void;
}

/**
 * Android's Back (and Esc) closes the open menu instead of leaving the page, where the browser has close watchers:
 * one watcher per menu opened (a dialog under it keeps its own, closed by the next Back).
 */
export class MenuCloseWatcher {
    private watcher: CloseWatcherLike | null = null;

    /** `close` is called when the watcher of the menu open fires. */
    constructor(private readonly close: () => void) {}

    /** A menu opened (`open`): a new watcher; closed: none. */
    watch(open: boolean): void {
        this.watcher?.destroy();
        this.watcher = null;
        const Watcher = (globalThis as { CloseWatcher?: new () => CloseWatcherLike }).CloseWatcher;
        if (!open || !Watcher) return;
        const watcher = new Watcher();
        watcher.onclose = () => {
            if (this.watcher === watcher) this.close();
        };
        this.watcher = watcher;
    }
}
