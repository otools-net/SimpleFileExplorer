import { ArchiveItem } from '../../core/models/archive.models';
import { LibraryItem } from '../../core/models/models';
import type { ExtractChoice } from '../../files/archives/extract.dialog';
import { quoted } from '../../files/file-dialog-texts';

/**
 * Extract… of the folder shown: `folder` with what it holds, or the whole archive (null: at its top); `unlock` given
 * so that the password is not asked again.
 */
export function extractFolderChoice(
    archive: LibraryItem,
    folder: { id: number; name: string } | null,
    unlock: string | null,
): ExtractChoice {
    return {
        path: archive.path,
        name: archive.name,
        unlock,
        folders: folder ? [folder.id] : undefined,
        what: folder ? quoted(folder.name) : undefined,
    };
}

/** Extract… of one entry: a folder with what it holds, or a file. */
export function extractEntryChoice(archive: LibraryItem, entry: ArchiveItem, unlock: string | null): ExtractChoice {
    return {
        path: archive.path,
        name: archive.name,
        unlock,
        what: quoted(entry.name),
        folders: entry.kind === 'folder' ? [entry.id] : undefined,
        files: entry.kind === 'folder' ? undefined : [entry.id],
    };
}
