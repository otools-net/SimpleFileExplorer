import { LibraryItem } from '../../core/models/models';
import { extensionOf } from '../file-extension';

/*
 * Design files (agents/docs/features/design-files.md). Kept in step with the server's `DesignFormats`: the server
 * takes a picture out of them for their thumbnail. This file is in the initial bundle (formats.ts): it stays small.
 */

/** Photoshop, Illustrator and EPS files: shown in the viewer by the server's picture of them. */
export const DESIGN_EXTENSIONS: ReadonlySet<string> = new Set(['psd', 'psb', 'ai', 'eps', 'epsf']);

/** A Photoshop, Illustrator or EPS file, shown by the picture the server takes out of it. */
export function isDesignFile(item: LibraryItem): boolean {
    return item.kind === 'file' && DESIGN_EXTENSIONS.has(extensionOf(item));
}

/** A design file the server may have a thumbnail of: those above and SVG drawings (still shown as text). */
export function hasDesignThumbnail(item: LibraryItem): boolean {
    return isDesignFile(item) || (item.kind === 'file' && extensionOf(item) === 'svg');
}
