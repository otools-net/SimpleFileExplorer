import { ArchiveItem } from '../../core/models/archive.models';
import { MenuEntry, MenuTarget } from '../../menus/context-menu';
import { archiveTexts } from './archive-texts';

/** What the menu of a row of an archive asks its view, and the actions its entries run. */
export interface RowMenuHost {
    /** The entry can be shown in place. */
    inPlace(entry: ArchiveItem): boolean;
    /** A file can be opened in a tab or downloaded: the right to download, and the archive unlocked if it must be. */
    canFetch(entry: ArchiveItem): boolean;
    canExtract(): boolean;
    url(entry: ArchiveItem, download: boolean): string;
    enter(folder: number): void;
    activate(entry: ArchiveItem): void;
    extractOne(entry: ArchiveItem): void;
}

/** New tab: an entry's data opened in a tab of its own, at `href`. */
export function newTabEntry(href: string): MenuEntry {
    return {
        id: 'newTab',
        label: archiveTexts.newTab(),
        icon: 'external',
        title: archiveTexts.newTabHint(),
        href,
        newTab: true,
    };
}

/** Extract…: the entry shown, or the archive (`title` says which), taken out into a folder of the library. */
export function extractEntry(title: string, run: () => void): MenuEntry {
    return { id: 'extract', label: archiveTexts.extract(), icon: 'extract', title, run };
}

/** Download: an entry's data saved, from `href`. */
export function downloadEntry(href: string): MenuEntry {
    return {
        id: 'download',
        label: archiveTexts.download(),
        icon: 'download',
        title: archiveTexts.downloadHint(),
        href,
    };
}

/**
 * The menu of a row: Open (a folder, or a file shown in place), else New tab and Download for a file that can be
 * fetched; Extract… when allowed. Empty when nothing can be done with it.
 */
export function rowMenuEntries(entry: ArchiveItem, host: RowMenuHost): MenuEntry[] {
    const entries: MenuEntry[] = [];
    if (entry.kind === 'folder')
        entries.push({
            id: 'open',
            label: archiveTexts.open(),
            icon: 'folder',
            title: archiveTexts.openFolderHint(),
            run: () => host.enter(entry.id),
        });
    else if (host.inPlace(entry))
        entries.push({
            id: 'open',
            label: archiveTexts.open(),
            icon: 'file',
            title: archiveTexts.showHereHint(),
            run: () => host.activate(entry),
        });
    else if (entry.kind === 'file' && host.canFetch(entry))
        entries.push(newTabEntry(host.url(entry, false)), downloadEntry(host.url(entry, true)));
    if ((entry.kind === 'folder' || entry.kind === 'file') && host.canExtract())
        entries.push({
            id: 'extract',
            label: archiveTexts.extract(),
            icon: 'extract',
            title: archiveTexts.extractOneHint(entry.name),
            run: () => host.extractOne(entry),
        });
    return entries;
}

/** The menu of a row of the archive at `archivePath`, holding `entries`. */
export function rowMenuTarget(archivePath: string, entry: ArchiveItem, entries: MenuEntry[]): MenuTarget {
    return { kind: 'file', key: `archive:${archivePath}:${entry.id}`, name: entry.name, entries: () => entries };
}

/** Previous (-1) or Next (1): the entry shown in place before or after the one shown, disabled at an end. */
export function stepEntry(
    direction: -1 | 1,
    viewer: { neighbour(direction: -1 | 1): number | null; step(direction: -1 | 1): void },
): MenuEntry {
    const previous = direction < 0;
    return {
        id: previous ? 'previous' : 'next',
        label: previous ? archiveTexts.previous() : archiveTexts.next(),
        icon: previous ? 'up' : 'down',
        title: previous ? archiveTexts.previousHint() : archiveTexts.nextHint(),
        disabled: viewer.neighbour(direction) === null,
        run: () => viewer.step(direction),
    };
}
