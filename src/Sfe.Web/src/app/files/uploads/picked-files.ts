import { PickedFile } from './upload.models';

/**
 * The files of a drop, folders walked (their files named by their path below the drop): from `DataTransferItem`s
 * where the browser can read folders, else the plain file list.
 */
export async function droppedFiles(data: DataTransfer): Promise<PickedFile[]> {
    const entries = [...(data.items ?? [])].map((item) =>
        item.kind === 'file' ? (item.webkitGetAsEntry?.() ?? null) : null,
    );
    const readable = entries.filter((entry) => entry !== null);
    if (!entries.length || readable.length < entries.length)
        return [...data.files].map((file) => ({ file, name: file.name }));
    const files: PickedFile[] = [];
    for (const entry of readable) await walk(entry, '', files);
    return files;
}

async function walk(entry: FileSystemEntry, prefix: string, files: PickedFile[]): Promise<void> {
    const name = prefix + entry.name;
    if (entry.isFile) {
        const file = await new Promise<File>((resolve, reject) => (entry as FileSystemFileEntry).file(resolve, reject));
        files.push({ file, name });
        return;
    }
    const reader = (entry as FileSystemDirectoryEntry).createReader();
    // readEntries answers a hundred or so at a time, then an empty list.
    for (;;) {
        const batch = await new Promise<FileSystemEntry[]>((resolve, reject) => reader.readEntries(resolve, reject));
        if (!batch.length) break;
        for (const child of batch) await walk(child, `${name}/`, files);
    }
}

/** The files of an `<input type="file">`, named by their path below the folder picked for a folder upload. */
export function pickedFiles(input: HTMLInputElement): PickedFile[] {
    return [...(input.files ?? [])].map((file) => ({ file, name: file.webkitRelativePath || file.name }));
}
