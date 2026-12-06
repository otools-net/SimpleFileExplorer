import { ApiError } from '../core/api/api-error';
import { TextFile } from '../formats/format.models';

/** The largest text a guest's text view reads whole (as the library's `api/files/text`). */
export const SHARED_TEXT_MAX_BYTES = 10 * 1024 * 1024;

/** A NUL in this many first bytes, without a UTF-16 mark, means the file isn't text (as the server decides). */
const SNIFF_BYTES = 8 * 1024;

/**
 * A shared file's bytes as the text views take them, decoded as the server decodes library files (`TextCodec`): a
 * byte order mark says UTF-8 or UTF-16; else strict UTF-8, else windows-1252. Read only: no version to save over.
 * Not text (a NUL near the start): 415, as the library's route answers.
 */
export function decodeSharedText(bytes: ArrayBuffer, modified: string | null): TextFile {
    const view = new Uint8Array(bytes);
    const { encoding, skip } = markOf(view);
    if (!encoding.startsWith('utf-16') && view.subarray(0, SNIFF_BYTES).includes(0))
        throw new ApiError(415, $localize`This file doesn't hold text.`, null, 'not-text');
    const text = decode(view.subarray(skip), encoding);
    return {
        text: text.value,
        encoding: text.encoding,
        lineEnding: lineEndingOf(text.value),
        version: `${view.length}-${modified ?? ''}`,
        size: view.length,
        modified: modified ?? '',
        access: null,
    };
}

function markOf(view: Uint8Array): { encoding: string; skip: number } {
    if (view[0] === 0xef && view[1] === 0xbb && view[2] === 0xbf) return { encoding: 'utf-8-bom', skip: 3 };
    if (view[0] === 0xff && view[1] === 0xfe) return { encoding: 'utf-16le', skip: 2 };
    if (view[0] === 0xfe && view[1] === 0xff) return { encoding: 'utf-16be', skip: 2 };
    return { encoding: '', skip: 0 };
}

function decode(view: Uint8Array, marked: string): { value: string; encoding: string } {
    if (marked === 'utf-8-bom') return { value: new TextDecoder('utf-8').decode(view), encoding: marked };
    if (marked) return { value: new TextDecoder(marked).decode(view), encoding: marked };
    try {
        return { value: new TextDecoder('utf-8', { fatal: true }).decode(view), encoding: 'utf-8' };
    } catch {
        return { value: new TextDecoder('windows-1252').decode(view), encoding: 'windows-1252' };
    }
}

/** The line endings of `text`: one kind, or `mixed`; `lf` for a text without any. */
export function lineEndingOf(text: string): 'lf' | 'crlf' | 'cr' | 'mixed' {
    const crlf = (text.match(/\r\n/g) ?? []).length;
    const lf = (text.match(/\n/g) ?? []).length - crlf;
    const cr = (text.match(/\r/g) ?? []).length - crlf;
    const kinds = [crlf && 'crlf', lf && 'lf', cr && 'cr'].filter(Boolean) as ('crlf' | 'lf' | 'cr')[];
    return kinds.length > 1 ? 'mixed' : (kinds[0] ?? 'lf');
}
