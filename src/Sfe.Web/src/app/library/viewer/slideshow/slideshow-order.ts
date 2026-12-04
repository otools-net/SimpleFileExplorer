import { LibraryItem } from '../../../core/models/models';
import { SlideshowHost } from './slideshow-host';

/** Files shown in shuffle that ← can go back to. */
const HISTORY_SIZE = 100;

/** What the order reads: which files are shown, and whether shuffle is on. */
export interface SlideshowOrderOptions {
    accept(): (item: LibraryItem) => boolean;
    shuffle(): boolean;
    /** A random number in [0, 1): `Math.random`, or a fixed one in tests. */
    random?: () => number;
}

/**
 * Which file the slideshow shows next. In order: the next one of the listing that it shows (loading the next pages),
 * and after the last one, the first one again. In shuffle: a random one of the files loaded so far (the client never
 * has the whole list), and ← goes back through those shown.
 */
export class SlideshowOrder {
    /** The file picked for shuffle's next step, known in advance so that it can be loaded before it is shown. */
    private upcoming: LibraryItem | null = null;
    private readonly history: LibraryItem[] = [];

    constructor(
        private readonly host: SlideshowHost,
        private readonly options: SlideshowOrderOptions,
    ) {}

    /** The file after the one shown; null when there is no other file to show. */
    async next(): Promise<LibraryItem | null> {
        const current = this.host.item();
        if (this.options.shuffle()) {
            const picked = this.peek();
            this.upcoming = null;
            if (picked && current) this.remember(current);
            return picked;
        }
        const next = (await this.host.target(1, this.options.accept())) ?? this.first();
        return next && next.path !== current?.path ? next : null;
    }

    /** The file before the one shown: in shuffle, the one shown before it. */
    async previous(): Promise<LibraryItem | null> {
        if (this.options.shuffle() && this.history.length) {
            this.upcoming = null;
            return this.history.pop() ?? null;
        }
        return this.host.target(-1, this.options.accept());
    }

    /** The file that `next` would give, among those loaded (none when it would load a page first). */
    peek(): LibraryItem | null {
        if (this.options.shuffle()) {
            // Picked before a swipe showed that very file: another one.
            if (this.upcoming?.path === this.host.item()?.path) this.upcoming = null;
            this.upcoming ??= this.pickRandom();
            return this.upcoming;
        }
        const accept = this.options.accept();
        const items = this.host.loaded();
        const at = items.findIndex((item) => item.path === this.host.item()?.path);
        const after = items.slice(at + 1).find(accept);
        return after ?? null;
    }

    /** The first file of the listing that the slideshow shows (the first page is always loaded). */
    private first(): LibraryItem | null {
        return this.host.loaded().find(this.options.accept()) ?? null;
    }

    private pickRandom(): LibraryItem | null {
        const accept = this.options.accept();
        const current = this.host.item()?.path;
        const others = this.host.loaded().filter((item) => item.path !== current && accept(item));
        if (!others.length) return null;
        const random = this.options.random ?? Math.random;
        return others[Math.floor(random() * others.length)];
    }

    private remember(item: LibraryItem): void {
        this.history.push(item);
        if (this.history.length > HISTORY_SIZE) this.history.shift();
    }
}
