import { ApiError } from '../core/api/api-error';
import { decodeSharedText, lineEndingOf } from './share-text-file';

const bytes = (...values: number[]) => new Uint8Array(values).buffer;
const utf8 = (text: string) => new TextEncoder().encode(text).buffer as ArrayBuffer;

describe('decodeSharedText', () => {
    it('reads UTF-8 without a mark', () => {
        const file = decodeSharedText(utf8('Hütte\r\nZwei'), '2026-01-02T00:00:00Z');

        expect(file.text).toBe('Hütte\r\nZwei');
        expect(file.encoding).toBe('utf-8');
        expect(file.lineEnding).toBe('crlf');
        expect(file.access).toBeNull();
    });

    it('reads the byte order marks of UTF-8 and UTF-16, leaving the mark out of the text', () => {
        expect(decodeSharedText(bytes(0xef, 0xbb, 0xbf, 0x41), null)).toMatchObject({
            text: 'A',
            encoding: 'utf-8-bom',
        });
        expect(decodeSharedText(bytes(0xff, 0xfe, 0x41, 0x00), null)).toMatchObject({
            text: 'A',
            encoding: 'utf-16le',
        });
        expect(decodeSharedText(bytes(0xfe, 0xff, 0x00, 0x41), null)).toMatchObject({
            text: 'A',
            encoding: 'utf-16be',
        });
    });

    it('reads windows-1252 when the bytes are not UTF-8', () => {
        const file = decodeSharedText(bytes(0x63, 0x61, 0x66, 0xe9), null);

        expect(file.text).toBe('café');
        expect(file.encoding).toBe('windows-1252');
    });

    it('refuses a file with a NUL near its start, as not text', () => {
        const error = (() => {
            try {
                decodeSharedText(bytes(0x50, 0x4b, 0x00, 0x01), null);
                return null;
            } catch (e) {
                return e;
            }
        })();

        expect(error).toBeInstanceOf(ApiError);
        expect((error as ApiError).status).toBe(415);
    });
});

describe('lineEndingOf', () => {
    it('names the one kind of line ending, or mixed', () => {
        expect(lineEndingOf('a\nb')).toBe('lf');
        expect(lineEndingOf('a\r\nb\r\n')).toBe('crlf');
        expect(lineEndingOf('a\rb')).toBe('cr');
        expect(lineEndingOf('a\nb\r\nc')).toBe('mixed');
        expect(lineEndingOf('one line')).toBe('lf');
    });
});
