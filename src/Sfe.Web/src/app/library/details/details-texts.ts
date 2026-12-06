import { formatSize } from '../../core/format';
import { icu } from '../../core/i18n/icu';
import { LibraryItem } from '../../core/models/models';

/** The heading of the panel when several items are selected: "3 items selected". */
export function selectedText(count: number): string {
    return icu($localize`{count, plural, one {# item selected} other {# items selected}}`, { count });
}

/** What the selection holds: "2 files and 1 folder". */
export function selectionHolds(items: readonly LibraryItem[]): string {
    const folders = items.filter((item) => item.kind === 'directory').length;
    const files = items.length - folders;
    const fileCount = icu($localize`{files, plural, one {# file} other {# files}}`, { files });
    const folderCount = icu($localize`{folders, plural, one {# folder} other {# folders}}`, { folders });
    if (!folders) return fileCount;
    if (!files) return folderCount;
    return $localize`:what the selection holds:${fileCount}:files: and ${folderCount}:folders:`;
}

/** The size of the files selected, folders left out: "12.5 MB in the files". Empty without files. */
export function selectionSize(items: readonly LibraryItem[]): string {
    const files = items.filter((item) => item.kind !== 'directory');
    if (!files.length) return '';
    const size = formatSize(files.reduce((sum, item) => sum + (item.size ?? 0), 0));
    return $localize`The files take up ${size}:size:. The size of the folders is not counted.`;
}

/** How many public links the session made of the item: "Shared in 2 public links". */
export function sharesText(count: number): string {
    return icu(
        $localize`{count, plural, =0 {Not shared by you} one {Shared by you in # public link} \
other {Shared by you in # public links}}`,
        { count },
    );
}

/** The summary of a search with nothing selected: "24 results". */
export function resultsText(count: number): string {
    return icu($localize`{count, plural, =0 {No results} one {# result} other {# results}}`, { count });
}
