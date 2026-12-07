import { icu } from '../../core/i18n/icu';
import { ApiError } from '../../core/api/api.service';
import { ComicFit, ComicMode } from './comic-layout';

/** The comic reader's texts that depend on its state: the choices, the pages shown, why a comic can't be read. */
export const comicTexts = {
    /** A layout's name in the list and in the "⋯" menu. */
    mode: (mode: ComicMode): string => {
        switch (mode) {
            case 'single':
                return $localize`:comic layout:One page`;
            case 'double':
                return $localize`:comic layout:Two pages`;
            default:
                return $localize`:comic layout:Scroll`;
        }
    },
    modeHint: (mode: ComicMode): string => {
        switch (mode) {
            case 'single':
                return $localize`Show one page at a time.`;
            case 'double':
                return $localize`Show two pages side by side, as in a printed book. The cover is shown alone.`;
            default:
                return $localize`Show all the pages one under the other, and scroll through them.`;
        }
    },
    /** A size's name in the list and in the "⋯" menu. */
    fit: (fit: ComicFit): string => {
        switch (fit) {
            case 'width':
                return $localize`:comic page size:Fit width`;
            case 'height':
                return $localize`:comic page size:Fit height`;
            default:
                return $localize`:comic page size:Original size`;
        }
    },
    fitHint: (fit: ComicFit): string => {
        switch (fit) {
            case 'width':
                return $localize`Make the pages as wide as the window.`;
            case 'height':
                return $localize`Make the pages as tall as the window.`;
            default:
                return $localize`Show the pages at the size of their pictures.`;
        }
    },
    layout: (label: string) => $localize`Layout: ${label}:layout:`,
    layoutHint: () => $localize`Choose whether you see one page, two pages, or all the pages in a column.`,
    size: (label: string) => $localize`Size: ${label}:size:`,
    sizeHint: () => $localize`Choose how large the pages are shown.`,
    rightToLeft: () => $localize`Right to left`,
    rightToLeftHint: () =>
        $localize`Read from right to left, as manga are read. The next page is then on the left, and ← turns to it.`,
    /** The buttons at the left and the right of the page box, whose page depends on the reading direction. */
    leftHint: (rightToLeft: boolean) =>
        rightToLeft ? $localize`Go to the next page (←).` : $localize`Go to the previous page (←).`,
    rightHint: (rightToLeft: boolean) =>
        rightToLeft ? $localize`Go to the previous page (→).` : $localize`Go to the next page (→).`,
    /** For the line at the bottom: "24 pages", "24 pictures" (a folder). */
    pageCount: (pages: number, more: boolean) =>
        more
            ? icu($localize`{pages, plural, one {# page so far} other {# pages so far}}`, { pages })
            : icu($localize`{pages, plural, one {# page} other {# pages}}`, { pages }),
    /** The pages shown: "Page 3 of 24", "Pages 2–3 of 24". */
    shown: (first: number, last: number, pages: number) =>
        first === last
            ? $localize`Page ${first}:page: of ${pages}:pages:`
            : $localize`Pages ${first}:first:–${last}:last: of ${pages}:pages:`,
    reading: (read: number) => icu($localize`Reading the comic's list of files… ({read, number} so far)`, { read }),
    folder: () => $localize`:a folder read as a comic book:Folder`,
    comic: () => $localize`:a kind of file:Comic book`,
    notAComic: () => $localize`This file can't be read as a comic book.`,
    /** Why the pages couldn't be listed, from the server's problem when it gives one. */
    couldNotRead: (error: unknown) => {
        const detail = error instanceof ApiError ? error.message : String((error as Error)?.message ?? error);
        return $localize`Could not read the comic book: ${/[.!?…]$/.test(detail) ? detail : `${detail}.`}:reason:`;
    },
};
