/**
 * The picture formats browsers can't show that the server shows through a JPEG of its own (`api/v1/pictures/…`):
 * HEIC pictures it decodes, camera RAW files through the preview the camera stored in them. Kept in step with the
 * server's `PictureFormats`.
 */
const HEIF = new Set(['heic', 'heif', 'hif']);
const RAW = new Set(['cr2', 'cr3', 'nef', 'arw', 'dng', 'raf']);

function extensionOf(item: { name: string }): string {
    const dot = item.name.lastIndexOf('.');
    return dot < 0 ? '' : item.name.slice(dot + 1).toLowerCase();
}

/** A camera RAW file: shown through its JPEG preview, marked "RAW". */
export function isRawPicture(item: { name: string; kind?: string }): boolean {
    return (item.kind === undefined || item.kind === 'image') && RAW.has(extensionOf(item));
}

/** A HEIC or RAW picture: the browser is given the server's JPEG, never the file itself. */
export function isConvertedPicture(item: { name: string; kind?: string }): boolean {
    return (
        (item.kind === undefined || item.kind === 'image') &&
        (HEIF.has(extensionOf(item)) || RAW.has(extensionOf(item)))
    );
}
