import { Rights } from '../core/rights';
import { AdminSection, page, settingsPage } from './admin-section.models';

/** The sections of the groups Library (scanning, files, keep alive, tags, duplicates) and Media. */
export const LIBRARY_MEDIA_SECTIONS: AdminSection[] = [
    {
        id: 'scanning',
        group: 'library',
        title: $localize`Scanning`,
        icon: 'scan',
        description: $localize`What scans leave out, which files are photos, videos and audio, and what scans read \
from them.`,
        subpages: [
            settingsPage(
                'skipped',
                $localize`The folders and files scans leave out, and hidden items.`,
                $localize`What to scan`,
                'skipped',
            ),
            page(
                'exclusions',
                $localize`Excluded folders`,
                $localize`The folders kept out of scans, trickplay or thumbnails: add, change and remove them.`,
                Rights.excludeFolders,
            ),
            settingsPage(
                'fileTypes',
                $localize`Which extensions are photos, videos and audio.`,
                $localize`File types`,
                'types',
            ),
            settingsPage(
                'indexing',
                $localize`What scans read from files (fingerprints, resolutions, durations), how many folders \
they read at once, and folders indexed as they are opened.`,
                $localize`Indexing`,
                'indexing',
            ),
        ],
    },
    {
        id: 'files',
        group: 'library',
        title: $localize`File management`,
        icon: 'folder',
        description: $localize`The trash, uploads in progress, the names new files and folders may have, and where \
SFE keeps its work files.`,
        subpages: [
            page(
                'trash',
                $localize`Trash`,
                $localize`What was moved to the trash: restore it, or delete it for good.`,
                Rights.deleteFiles,
                Rights.deletePermanently,
            ),
            page(
                'uploads',
                $localize`Uploads`,
                $localize`Everyone's unfinished uploads: how far they got, and cancelling them.`,
                Rights.fileSettings,
            ),
            settingsPage(
                'files',
                $localize`How deleting works, how long the trash keeps things, limits of copies, uploads and zips, \
names, and where SFE keeps its work files.`,
            ),
        ],
    },
    {
        id: 'keepAlive',
        group: 'library',
        title: $localize`Keep alive`,
        icon: 'refresh',
        description: $localize`Stops the file server from dropping the library folder's connection while nobody uses \
it.`,
        subpages: [
            page(
                'status',
                $localize`Status`,
                $localize`Whether the library folder is on a network share and what the last pings found; ping it \
now.`,
                Rights.keepAliveSettings,
            ),
            settingsPage(
                'keepAlive',
                $localize`Whether the library folder is kept alive, how often, and how long a ping may take.`,
            ),
        ],
    },
    {
        id: 'tags',
        group: 'library',
        title: $localize`Tags`,
        icon: 'tag',
        description: $localize`Create, edit and delete tags; the tag sidebar and the tag history.`,
        subpages: [
            page('list', $localize`All tags`, $localize`Create, edit and delete the space's tags.`, Rights.manageTags),
            settingsPage('tags', $localize`How many tags the sidebar shows, and the history of the tags given.`),
        ],
    },
    {
        id: 'tracking',
        group: 'library',
        title: $localize`Duplicates & moves`,
        icon: 'copy',
        description: $localize`Identical files, similar videos and pictures, and files with tags, ratings or \
favourites that were moved or renamed.`,
        subpages: [
            page(
                'duplicates',
                $localize`Duplicates`,
                $localize`Groups of identical files, and removing the extra copies.`,
                Rights.duplicates,
            ),
            page(
                'similar',
                $localize`Similar videos`,
                $localize`Videos showing the same pictures as other files: another resolution, quality or format, or \
trimmed.`,
                Rights.similarVideos,
            ),
            page(
                'pictures',
                $localize`Similar pictures`,
                $localize`Pictures that look like other pictures.`,
                Rights.similarVideos,
            ),
            page(
                'missing',
                $localize`Moved files`,
                $localize`Files with tags, ratings or favourites that are no longer where they were, and where they \
went.`,
                Rights.missingFiles,
            ),
            settingsPage(
                'tracking',
                $localize`The smallest duplicates, how alike similar videos must be, and how moved files keep their \
tags, ratings and favourites.`,
            ),
        ],
    },
    {
        id: 'thumbnails',
        group: 'media',
        title: $localize`Thumbnails`,
        icon: 'image',
        description: $localize`The thumbnails of photos and videos in the listings and the viewer.`,
        subpages: [settingsPage('thumbnails')],
    },
    {
        id: 'trickplay',
        group: 'media',
        title: $localize`Trickplay`,
        icon: 'trickplay',
        description: $localize`Frames along each video, shown above the player's seek bar and when the pointer is over \
a video.`,
        subpages: [
            page(
                'activity',
                $localize`Activity`,
                $localize`What the trickplay task is working on, what is waiting, and what it did last.`,
                Rights.manageTrickplay,
            ),
            settingsPage(
                'trickplay',
                $localize`Which videos get trickplay, its frames, and how much of the server it uses.`,
            ),
        ],
    },
    {
        id: 'editor',
        group: 'media',
        title: $localize`Picture editor`,
        icon: 'crop',
        description: $localize`Where the pictures edited in the viewer are saved, and their quality.`,
        subpages: [settingsPage('editor')],
    },
];
