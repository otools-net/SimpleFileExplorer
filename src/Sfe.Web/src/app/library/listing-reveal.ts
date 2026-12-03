import { afterNextRender, inject, Injector, signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { baseName, parentPath } from '../core/paths';
import { ToastService } from '../core/feedback/toast.service';
import { isViewable } from '../formats/formats';
import { Dialogs } from './dialogs.service';
import { LibraryRoute } from './library-route';

/** A file shown by `reveal` is looked for among this many items of its folder at most (pages are loaded until then). */
export const REVEAL_LIMIT = 2000;
/** How long (ms) a revealed file stays highlighted. */
const REVEAL_HIGHLIGHT = 2500;

/** What `ListingReveal` reads of the listing (`ListingStore`). */
export interface RevealHost {
    route: () => LibraryRoute;
    status: () => 'loading' | 'ready' | 'error';
    generation: () => number;
    items: () => LibraryItem[];
    hasMore: () => boolean;
    loadMore: () => Promise<boolean>;
    navigate: (changes: Partial<LibraryRoute>) => void;
}

/**
 * A file shown in its folder (a quick link): its folder listed, its pages loaded until it is there, then the file
 * highlighted for a moment and scrolled to, or opened in the viewer. Made by `ListingStore`, in its injection context.
 */
export class ListingReveal {
    private readonly toasts = inject(ToastService);
    private readonly injector = inject(Injector);
    private readonly dialogs = inject(Dialogs);

    /** The file `reveal` just showed, highlighted for a moment. */
    readonly revealed = signal<string | null>(null);
    /** The file to show once its folder is listed, see `reveal`. */
    private revealing: string | null = null;
    private revealTimer = 0;

    constructor(private readonly host: RevealHost) {}

    /** See `ListingStore.reveal`. */
    reveal(path: string, c: number | null, fromAnotherPage: boolean): void {
        const route = this.host.route();
        const listed = !route.q && (route.c ?? null) === c && route.path === parentPath(path);
        if (listed && !fromAnotherPage && this.host.status() === 'ready') {
            void this.show(path, this.host.generation());
            return;
        }
        this.revealing = path;
        this.host.navigate({ c, path: parentPath(path), q: '', all: false });
    }

    /** `route` was just listed (its `generation`): the file waiting for its folder is shown, and forgotten anyway. */
    listed(route: LibraryRoute, generation: number): void {
        const reveal = this.revealing;
        this.revealing = null;
        if (reveal !== null && !route.q && parentPath(reveal) === route.path) void this.show(reveal, generation);
    }

    /** Highlights the listed item `path` for a moment and scrolls it into view (then runs `then`). */
    highlight(path: string, then?: () => void): void {
        clearTimeout(this.revealTimer);
        this.revealed.set(path);
        this.revealTimer = setTimeout(() => this.revealed.set(null), REVEAL_HIGHLIGHT);
        afterNextRender(
            () => {
                const element = [...document.querySelectorAll('sfe-listing [data-path]')].find(
                    (candidate) => candidate.getAttribute('data-path') === path,
                );
                element?.scrollIntoView?.({ block: 'center' });
                then?.();
            },
            { injector: this.injector },
        );
    }

    private async show(path: string, generation: number): Promise<void> {
        const host = this.host;
        while (
            !host.items().some((item) => item.path === path) &&
            host.hasMore() &&
            host.items().length < REVEAL_LIMIT
        ) {
            if (!(await host.loadMore()) || generation !== host.generation()) return;
        }
        const item = host.items().find((candidate) => candidate.path === path);
        if (generation !== host.generation()) return;
        if (!item) {
            this.notFound(path);
            return;
        }
        this.highlight(path, () => {
            if (isViewable(item)) this.dialogs.viewer()?.open(item);
        });
    }

    private notFound(path: string): void {
        const name = baseName(path);
        const limit = REVEAL_LIMIT.toLocaleString();
        this.toasts.show(
            this.host.hasMore()
                ? $localize`“${name}:name:” is not among the first ${limit}:limit: items of this folder. \
Scroll down to find it.`
                : $localize`“${name}:name:” is not in this folder any more.`,
        );
    }
}
