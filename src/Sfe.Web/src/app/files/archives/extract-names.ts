import { icu } from '../../core/i18n/icu';

// Apart from the Extract dialog, so that the menus naming what an extraction makes don't bring the dialog into the
// first download (it is one of the deferred listing dialogs).

/** The archive's name without what makes it an archive (the server's `FileJobs.StemOf`): `trip.tar.gz` → `trip`. */
export function stemOf(name: string): string {
    const lower = name.toLowerCase();
    for (const suffix of ['.tar.gz', '.tar.bz2', '.tar.xz'])
        if (lower.endsWith(suffix) && name.length > suffix.length) return name.slice(0, -suffix.length);
    const dot = name.lastIndexOf('.');
    return dot > 0 ? name.slice(0, dot) : name;
}

/** The hint of extracting several archives selected, each beside it (the item menu, the selection bar). */
export function extractEachTitle(count: number): string {
    return icu(
        $localize`{count, plural, \
one {Extract the archive here, in the background, into a new folder named after it.} \
other {Extract the # archives here, in the background, each into a new folder named after it.}}`,
        { count },
    );
}
