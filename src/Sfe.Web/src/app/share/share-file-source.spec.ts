import { LibraryItem } from '../core/models/models';
import { guestFormatOf, sharedFileSource, SharedFiles } from './share-file-source';
import { SharedApi } from './shared-api';

function file(name: string, kind: LibraryItem['kind'] = 'file', size = 10): LibraryItem {
    return { name, path: `3/${name}`, kind, extension: name.split('.').pop() ?? null, size, modified: null };
}

function files(canDownload: boolean, bytes = vi.fn()): SharedFiles {
    // Its addresses only (no HttpClient): the bytes are the test's.
    const api = Object.assign(Object.create(SharedApi.prototype) as SharedApi, { bytes });
    return { api, id: () => 7, canDownload: () => canDownload };
}

describe('guestFormatOf', () => {
    it('shows pictures, videos and audio whether or not the share gives downloads', () => {
        expect(guestFormatOf(file('a.jpg', 'image'), false)?.id).toBe('image');
        expect(guestFormatOf(file('a.webm', 'video'), false)?.id).toBe('video');
        expect(guestFormatOf(file('a.mp3', 'audio'), false)?.id).toBe('audio');
    });

    it('shows plain text always, and the documents the server sends as downloads only when it gives them', () => {
        expect(guestFormatOf(file('notes.txt'), false)).not.toBeNull();
        expect(guestFormatOf(file('notes.md'), false)).toBeNull();
        expect(guestFormatOf(file('book.pdf'), false)).toBeNull();
        expect(guestFormatOf(file('notes.md'), true)?.id).toBe('markdown');
        expect(guestFormatOf(file('book.pdf'), true)?.id).toBe('pdf');
        expect(guestFormatOf(file('plan.json'), true)?.id).toBe('json');
    });

    it('shows nothing that needs the library routes: books, archives, Flash', () => {
        expect(guestFormatOf(file('book.epub'), true)).toBeNull();
        expect(guestFormatOf(file('trip.zip'), true)).toBeNull();
        expect(guestFormatOf(file('game.swf'), true)).toBeNull();
    });
});

describe('sharedFileSource', () => {
    it('reads a shared file through the share and saves it only when downloads are given', async () => {
        const bytes = vi.fn(async () => new TextEncoder().encode('hello').buffer);
        const item = file('notes.txt');
        const source = sharedFileSource(files(true, bytes), item);
        const viewOnly = sharedFileSource(files(false), item);

        const text = await source.textFile(item);

        expect(text.text).toBe('hello');
        expect(bytes).toHaveBeenCalledWith('api/v1/shared/7/raw?path=3%2Fnotes.txt', undefined);
        expect(source.library).toBe(false);
        expect(source.original(item)).toBe('api/v1/shared/7/raw?path=3%2Fnotes.txt');
        expect(source.download(item)).toBe('api/v1/shared/7/raw?path=3%2Fnotes.txt&download=true');
        expect(viewOnly.download(item)).toBeNull();
    });

    it('refuses a text too large to read whole without asking the server', async () => {
        const bytes = vi.fn();
        const item = file('huge.txt', 'file', 50 * 1024 * 1024);

        await expect(sharedFileSource(files(true, bytes), item).textFile(item)).rejects.toMatchObject({
            status: 413,
        });
        expect(bytes).not.toHaveBeenCalled();
    });

    it('leads a document`s relative links to the share`s files', () => {
        const source = sharedFileSource(files(true), file('guide.md'));

        expect(source.documents?.path).toBe('3/guide.md');
        expect(source.documents?.links.file('3/pic.jpg')).toBe('api/v1/shared/7/raw?path=3%2Fpic.jpg');
    });
});
