// The scratch library's path on this machine, as a RegExp source that matches it in a page's text (either slash, any
// case when used with the `i` flag), so that shots replace it with D:\Media wherever the work folder is (--work).
import path from 'node:path';

/** The source of a RegExp matching `folder` (absolute or relative to the current folder) with \ or / between parts. */
export function libraryPattern(folder) {
    const parts = path.resolve(folder).split(/[\\/]+/).filter(Boolean);
    return parts.map((p) => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('[\\\\/]');
}
