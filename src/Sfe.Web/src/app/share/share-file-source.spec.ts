import { ApiError } from '../core/api/api-error';
import { LibraryItem } from '../core/models/models';
import { guestFormatOf, sharedFileSource, SharedFiles } from './share-file-source';
import { SharedApi } from './shared-api';

function file(name: string, kind: LibraryItem['kind'] = 'file', size = 10): LibraryItem {
    return { name, path: `3/${name}`, kind, extension: name.split('.').pop() ?? null, size, modified: null };
}

function files(canDownload: boolean, bytes = vi.fn(), renewed = vi.fn(async () => false)): SharedFiles {
    // Its addresses only (no HttpClient): the bytes are the test's.
    const api = Object.assign(Object.create(SharedApi.prototype) as SharedApi, { bytes });
    return { api, id: () => 7, canDownload: () => canDownload, pass: () => 1, renewed };
}

describe('guestFormatOf', () => {
    it('shows pictures, videos, audio and the documents with a viewer, whatever the share gives', () => {
        expect(guestFormatOf(file('a.jpg', 'image'))?.id).toBe('image');
        expect(guestFormatOf(file('a.webm', 'video'))?.id).toBe('video');
        expect(guestFormatOf(file('a.mp3', 'audio'))?.id).toBe('audio');
        expect(guestFormatOf(file('notes.txt'))).not.toBeNull();
        expect(guestFormatOf(file('notes.md'))?.id).toBe('markdown');
        expect(guestFormatOf(file('book.pdf'))?.id).toBe('pdf');
        expect(guestFormatOf(file('plan.json'))?.id).toBe('json');
        expect(guestFormatOf(file('trip.epub'))?.id).toBe('epub');
    });

    it('shows nothing that needs the library routes: archives, Flash, subtitles', () => {
        expect(guestFormatOf(file('trip.zip'))).toBeNull();
        expect(guestFormatOf(file('game.swf'))).toBeNull();
        expect(guestFormatOf(file('film.srt'))).toBeNull();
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

    it('reads a text again once when its 404 was the pass ending', async () => {
        const bytes = vi
            .fn()
            .mockRejectedValueOnce(new ApiError(404, 'Gone', null, 'share-gone'))
            .mockResolvedValueOnce(new TextEncoder().encode('again').buffer);
        const renewed = vi.fn(async () => true);
        const item = file('notes.txt');

        const text = await sharedFileSource(files(true, bytes, renewed), item).textFile(item);

        expect(text.text).toBe('again');
        expect(renewed).toHaveBeenCalledWith(1);
        expect(bytes).toHaveBeenCalledTimes(2);
    });

    it('gives up on a 404 that was not the pass', async () => {
        const bytes = vi.fn().mockRejectedValue(new ApiError(404, 'Gone', null, 'share-gone'));
        const item = file('notes.txt');

        await expect(sharedFileSource(files(true, bytes), item).textFile(item)).rejects.toMatchObject({ status: 404 });
        expect(bytes).toHaveBeenCalledTimes(1);
    });

    it('opens a shared book from the share`s own route', () => {
        const book = file('trip.epub');
        const single = { ...book, path: '' };

        expect(sharedFileSource(files(true), book).book?.(book)).toMatch(/shared\/7\/epub\/My90cmlwLmVwdWI\/$/);
        expect(sharedFileSource(files(true), single).book?.(single)).toMatch(/shared\/7\/epub\/-\/$/);
    });

    it('leads a document`s relative links to the share`s files', () => {
        const source = sharedFileSource(files(true), file('guide.md'));

        expect(source.documents?.path).toBe('3/guide.md');
        expect(source.documents?.links.file('3/pic.jpg')).toBe('api/v1/shared/7/raw?path=3%2Fpic.jpg');
    });
});
