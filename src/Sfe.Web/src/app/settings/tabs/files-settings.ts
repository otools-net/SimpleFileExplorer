import type { SettingTab } from '../settings-schema';

/**
 * The Picture editor and File management tabs of the settings.
 */

export const EDITOR_SETTINGS: SettingTab = {
    id: 'editor',
    title: $localize`Picture editor`,
    intro: $localize`The Edit button of the viewer crops pictures. The result is saved as a new file, or over the \
original by those allowed to replace files (its previous version is kept in the trash).`,
    groups: [
        {
            title: $localize`Saving`,
            fields: [
                {
                    key: 'editor.outputFolder',
                    label: $localize`Folder for edited pictures`,
                    type: 'text',
                    placeholder: $localize`:folder name:Edited`,
                    hint: $localize`A folder of the library (a path from its top) where edited pictures are saved, \
in the same folders as their originals. Empty: next to the original.`,
                    help: $localize`With Edited, Photos/2024/beach.jpg is saved as Edited/Photos/2024/beach.jpg; \
the folder is created when first needed. Empty, it is saved as “beach (edited).jpg” next to the original. Existing \
files are never replaced: a number is added to the name.`,
                },
                {
                    key: 'editor.quality',
                    label: $localize`Quality (JPEG and WebP)`,
                    type: 'number',
                    min: 10,
                    max: 100,
                    hint: $localize`How much detail JPEG and WebP pictures keep when saved: higher is sharper and \
larger.`,
                    help: $localize`PNG pictures are saved without loss; other formats are saved as PNG.`,
                },
            ],
        },
    ],
};

export const FILE_SETTINGS: SettingTab = {
    id: 'files',
    title: $localize`File management`,
    intro: $localize`Creating folders, renaming, moving, copying, uploading and deleting files and folders from the \
listing, for the groups given those rights (Spaces & accounts).`,
    groups: [
        {
            title: $localize`Deleting`,
            fields: [
                {
                    key: 'files.deletePermanently',
                    label: $localize`Always delete permanently`,
                    type: 'checkbox',
                    hint: $localize`Every delete skips the trash: files are gone at once, and only those who may \
delete permanently can delete.`,
                    help: $localize`What is already in the trash stays there.`,
                },
                {
                    key: 'files.trash.retentionDays',
                    label: $localize`Days in the trash`,
                    type: 'number',
                    min: 0,
                    max: 3650,
                    hint: $localize`Items are deleted for good after this many days in the trash. 0 keeps them \
until the trash is emptied.`,
                    help: $localize`A background task does it: Background tasks › Trash purge.`,
                },
            ],
        },
        {
            title: $localize`Activity`,
            fields: [
                {
                    key: 'files.activity.enabled',
                    label: $localize`Keep the activity`,
                    type: 'checkbox',
                    hint: $localize`SFE keeps a list of the files that are added, moved, renamed, deleted and tagged \
in this space, and shows it on the Activity page.`,
                    help: $localize`Each person sees only the folders that they can see. When you turn the activity \
off, SFE stops adding to the list, and the lines that it kept go away with age.`,
                },
                {
                    key: 'files.activity.retentionDays',
                    label: $localize`Days the activity is kept`,
                    type: 'number',
                    min: 0,
                    max: 3650,
                    hint: $localize`SFE removes the lines of the activity that are older than this many days. 0 keeps \
them until the space has 50,000 lines.`,
                    help: $localize`A space keeps 50,000 lines of activity at most, whatever this setting says. SFE \
removes the oldest lines first.`,
                },
            ],
        },
        {
            title: $localize`Copies, uploads and downloads`,
            fields: [
                {
                    key: 'files.minimumFreeSpaceMegabytes',
                    label: $localize`Free space kept by copies and uploads (MB)`,
                    type: 'number',
                    min: 0,
                    max: 1048576,
                    hint: $localize`A copy or an upload is refused when it would leave less free space than this on \
the drive it goes to. 0: they may fill the drive.`,
                },
                {
                    key: 'files.uploads.maxFileSizeMegabytes',
                    label: $localize`Largest file to upload (MB)`,
                    type: 'number',
                    min: 0,
                    max: 1073741823,
                    hint: $localize`Larger files are refused before they are sent. 0: no limit (only the free space \
kept counts).`,
                },
                {
                    key: 'files.uploads.keepUnfinishedHours',
                    label: $localize`Keep unfinished uploads for (hours)`,
                    type: 'number',
                    min: 1,
                    max: 8760,
                    hint: $localize`An upload that receives nothing for this long is removed, with what it \
received.`,
                    help: $localize`Until then, picking the same file again carries on where it stopped.`,
                },
                {
                    key: 'files.maxArchiveMegabytes',
                    label: $localize`Largest zip to download (MB)`,
                    type: 'number',
                    min: 0,
                    max: 1073741823,
                    hint: $localize`Downloading several files or a folder makes one zip; a larger one is refused \
before it starts. 0: no limit.`,
                    help: $localize`The size is what the index knows of the files: folders not in the index count \
for nothing.`,
                },
            ],
        },
        {
            title: $localize`Names`,
            fields: [
                {
                    key: 'files.portableNames',
                    label: $localize`Only names Windows accepts`,
                    type: 'checkbox',
                    hint: $localize`New names must also work on Windows. Keep it on when the library is shared with \
Windows computers or may move to one.`,
                    help: $localize`That means no < > : " \\ | ? *, no name ending with a dot or a space, and no \
CON, NUL, COM1… A Windows server always refuses them.`,
                },
            ],
        },
        {
            title: $localize`Network drive`,
            fields: [
                {
                    key: 'webDav.enabled',
                    label: $localize`Open the space as a network drive (WebDAV)`,
                    type: 'checkbox',
                    hint: $localize`When this is on, people can open the space's files from Windows Explorer, macOS \
Finder or a WebDAV app. They sign in with an access token, so access tokens must be allowed too.`,
                    help: $localize`Only the groups that have the right “Use the space as a network drive” can do \
it, and folder rules apply as in the browser. The address is shown when someone makes an access token \
for WebDAV (My account › Access tokens).`,
                },
                {
                    key: 'webDav.macMetadata',
                    label: $localize`macOS Finder's own files`,
                    type: 'select',
                    options: [
                        ['discard', $localize`Throw them away`],
                        ['keep', $localize`Keep them`],
                    ],
                    hint: $localize`This decides what SFE should do with the files that Finder writes beside \
each file (._name) and in each folder (.DS_Store).`,
                    help: $localize`When SFE throws them away, Finder is told that they were saved, but they \
never reach the space, so other apps and people don't see them. Finder tags are lost then. When SFE keeps \
them, they are saved and listed like any other file.`,
                },
                {
                    key: 'webDav.lockMinutes',
                    label: $localize`Longest lock (minutes)`,
                    type: 'number',
                    min: 1,
                    max: 1440,
                    hint: $localize`This sets how long a file that a network drive locks can stay locked before the \
app renews the lock. It is 1 to 1440 minutes.`,
                    help: $localize`Apps such as Microsoft Office lock a file while they edit it, so that other apps \
on the network drive can't change it. An app that asks for a longer lock gets this length. If the app stops without \
removing its lock, the file is free again after this time. Locks don't stop changes made in the browser, and they \
end when the server restarts.`,
                },
            ],
        },
        {
            title: $localize`Work folder`,
            fields: [
                {
                    key: 'files.workFolder',
                    label: $localize`Where SFE keeps its work files`,
                    type: 'select',
                    options: [
                        ['library', $localize`In the library`],
                        ['server', $localize`On the server`],
                    ],
                    hint: $localize`Where the trash and unfinished uploads are kept.`,
                    help: $localize`In the library (a hidden .sfe folder at its top), they stay on the library's \
drive, so moving a file there is instant. In the server's data folder, the library holds nothing of SFE's, but \
large files are copied from one drive to the other. The name .sfe at the top of the library stays reserved either \
way.`,
                },
            ],
        },
    ],
};
