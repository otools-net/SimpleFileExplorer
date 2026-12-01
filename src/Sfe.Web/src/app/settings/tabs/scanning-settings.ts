import type { SettingTab } from '../settings-schema';

/**
 * The tabs of the Scanning section of the settings: what scans skip, file types and what scans read.
 */

export const SKIPPED_SETTINGS: SettingTab = {
    id: 'skipped',
    title: $localize`What to scan`,
    groups: [
        {
            title: $localize`Skipped by scans`,
            fields: [
                {
                    key: 'scan.ignoredDirectories',
                    label: $localize`Ignored folders`,
                    type: 'list',
                    placeholder: '$RECYCLE.BIN',
                    hint: $localize`Scans skip every folder that has one of these names, with everything inside it. \
Write names, not paths, one per line.`,
                    help: $localize`Files of these folders that are already in the index stay there until the next \
scan of the folder above them.`,
                },
                {
                    key: 'scan.ignoredFiles',
                    label: $localize`Ignored files`,
                    type: 'list',
                    placeholder: 'Thumbs.db',
                    hint: $localize`Scans skip every file that has one of these names. Write one name per line.`,
                },
                {
                    key: 'scan.excludedFolders',
                    label: $localize`Excluded folders`,
                    type: 'list',
                    placeholder: 'Downloads\nMovies/Old',
                    hint: $localize`Scans leave out these folders and the folders inside them. Write each folder as \
a path from the top of the library, one per line.`,
                    help: $localize`The index keeps what it already knows about these folders, but scans no longer \
update it. You can also add and remove folders with “Scans and previews…” in a folder's menu, or in Scanning › \
Excluded folders. ⋮ › Remove from index removes a folder from the index and can add it here as well.`,
                },
            ],
        },
        {
            title: $localize`Hidden items`,
            fields: [
                {
                    key: 'showHiddenItems',
                    label: $localize`Show hidden files and folders`,
                    type: 'checkbox',
                    hint: $localize`Listings and scans then include the items that are marked hidden or system. On \
Linux and macOS, these are the items whose names start with a dot.`,
                },
            ],
        },
    ],
};

export const FILE_TYPE_SETTINGS: SettingTab = {
    id: 'fileTypes',
    title: $localize`File types`,
    groups: [
        {
            title: $localize`File types`,
            key: 'fileTypes',
            hint: $localize`The extension of a file decides whether it is a photo, a video, audio or text.`,
            fields: [
                {
                    key: 'fileTypes.images',
                    label: $localize`Photos`,
                    type: 'extensions',
                    hint: $localize`Files with these extensions open in the photo viewer and get thumbnails. \
Separate the extensions with commas.`,
                },
                {
                    key: 'fileTypes.videos',
                    label: $localize`Videos`,
                    type: 'extensions',
                    hint: $localize`Files with these extensions play in the video player and get thumbnails and \
trickplay.`,
                },
                {
                    key: 'fileTypes.audio',
                    label: $localize`Audio`,
                    type: 'extensions',
                    hint: $localize`Files with these extensions play in the audio player. Files with other \
extensions open in a new tab.`,
                },
                {
                    key: 'fileTypes.text',
                    label: $localize`More text files`,
                    type: 'extensions',
                    hint: $localize`Files with these extensions open in the text viewer, in addition to those that \
it already knows, for example dat, out, sub. You can't add media extensions.`,
                    help: $localize`The text viewer already knows .txt, .log, .md, .json, .xml, code and scripts.`,
                },
            ],
        },
    ],
};

export const INDEXING_SETTINGS: SettingTab = {
    id: 'indexing',
    title: $localize`Indexing`,
    groups: [
        {
            title: $localize`Read from files`,
            fields: [
                {
                    key: 'scan.computeHashes',
                    label: $localize`Fingerprint files`,
                    type: 'checkbox',
                    hint: $localize`Reads the start of each new or changed file to find duplicates and recognise \
moved files.`,
                    help: $localize`Fingerprinting makes scans slower, especially over the network.`,
                },
                {
                    key: 'scan.readResolution',
                    label: $localize`Read resolutions and durations`,
                    type: 'checkbox',
                    hint: $localize`Reads the size in pixels of photos and videos, and how long videos and audio \
last. SFE shows these values, and you can search by them (w:, h:, r:, d:).`,
                    help: $localize`The next scan reads the files that are already in the index. Videos and audio \
need ffmpeg, which makes scanning new videos and audio slower.`,
                },
            ],
        },
        {
            title: $localize`As you browse`,
            fields: [
                {
                    key: 'scan.indexWhenListed',
                    label: $localize`Index folders as they are opened`,
                    type: 'checkbox',
                    hint: $localize`When someone opens a folder, SFE indexes that folder only, in the background, at \
most once every 10 minutes.`,
                    help: $localize`The new files of the folder then show their tags, resolutions and durations, \
and searches find them, without waiting for the next scan. The folders inside the opened folder are left to scans. \
Excluded folders are not indexed.`,
                },
            ],
        },
        {
            title: $localize`Performance`,
            fields: [
                {
                    key: 'scan.parallelism',
                    label: $localize`Folders scanned at once`,
                    type: 'number',
                    min: 1,
                    max: 64,
                    hint: $localize`A higher number is faster on SSDs and fast network drives. A lower number is \
gentler on spinning disks.`,
                },
            ],
        },
    ],
};
