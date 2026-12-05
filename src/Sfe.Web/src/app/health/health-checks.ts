import { Params } from '@angular/router';
import { routeParams } from '../library/library-route';
import { SortField } from '../library/library.models';

/** A ready-made search of the Library health page. */
export interface HealthCheck {
    id: string;
    /** The search it runs, in the whole library. */
    query: string;
    /** The order its results open in; '' for the search's default (by folder). */
    sort: SortField | '';
    desc: boolean;
    title: string;
    /** What it finds, and what to do about it. */
    description: string;
}

/**
 * The searches of the Library health page, in the order it shows them. Each is an ordinary search
 * (agents/docs/features/library-health.md): the page counts its matches and opens it in the listing.
 */
export function healthChecks(): HealthCheck[] {
    return [
        {
            id: 'temp',
            query: 'health:temp',
            sort: '',
            desc: false,
            title: $localize`Temporary and junk files`,
            description: $localize`Files that programs and systems leave behind, such as .tmp files, downloads that \
never finished, Thumbs.db, .DS_Store and the lock files of office programs. You can usually delete them.`,
        },
        {
            id: 'empty',
            query: 's:=0',
            sort: '',
            desc: false,
            title: $localize`Empty files`,
            description: $localize`Files of 0 bytes. Some programs need theirs, so look at where they are before you \
delete them.`,
        },
        {
            id: 'broken',
            query: 'health:broken',
            sort: '',
            desc: false,
            title: $localize`Media that can't be read`,
            description: $localize`Photos whose size, and videos and audio files whose length, a scan couldn't read. \
They may be damaged, or only partly copied.`,
        },
        {
            id: 'badext',
            query: 'health:badext',
            sort: '',
            desc: false,
            title: $localize`Content that doesn't match the extension`,
            description: $localize`Files whose first bytes aren't what their extension says, for example a picture \
named .mp4 or a web page named .jpg. Renaming them may be enough.`,
        },
        {
            id: 'name',
            query: 'health:name',
            sort: '',
            desc: false,
            title: $localize`Names that other systems refuse`,
            description: $localize`Names that Windows or other systems can't store, for example with a “?” or a “:” \
in them. These files can't be copied to such a disk as they are.`,
        },
        {
            id: 'big',
            query: 's:>=1gb',
            sort: 'size',
            desc: true,
            title: $localize`Biggest files`,
            description: $localize`Files of 1 GB or more, the biggest first. They are where most of the space goes.`,
        },
    ];
}

/** The query parameters of the listing page running `check` in the whole library. */
export function healthCheckParams(check: HealthCheck): Params {
    return routeParams({ c: null, path: '', q: check.query, sort: check.sort, desc: check.desc });
}
