import { ArchiveItem } from '../../core/models/archive.models';
import { pathToken } from '../../core/paths';
import { entryIcon, entryItem, entryPath, entryUrl, entryWhere, filePlace, linkedEntry } from './archive-entries';

const entry = (name: string, more: Partial<ArchiveItem> = {}): ArchiveItem => ({
    kind: 'file',
    id: 10,
    name,
    size: 2048,
    packed: 1000,
    modified: null,
    encrypted: false,
    ...more,
});

describe('archive entries', () => {
    it('addresses an entry by its id, or by its path when only that is known, with download and unlock', () => {
        const token = pathToken('Media/trip.zip');
        expect(entryUrl('Media/trip.zip', entry('photo #1.jpg'), false, null)).toBe(
            `api/v1/files/explore/entry/${token}/10/photo%20%231.jpg`,
        );
        expect(entryUrl('Media/trip.zip', entry('a b.txt', { id: 0, at: 'docs/a b.txt' }), true, 'u1')).toBe(
            `api/v1/files/explore/entry/${token}/at/docs/a%20b.txt?download=true&unlock=u1`,
        );
    });

    it('gives each row the icon of its kind, or of its extension for a file', () => {
        expect(entryIcon(entry('Day 1', { kind: 'folder' }))).toBe('folder');
        expect(entryIcon(entry('passwd', { kind: 'link' }))).toBe('external');
        expect(entryIcon(entry('a.JPG'))).toBe('image');
        expect(entryIcon(entry('clip.mkv'))).toBe('video');
        expect(entryIcon(entry('song.opus'))).toBe('audio');
        expect(entryIcon(entry('notes.txt'))).toBe('file');
    });

    it("shortens a result's folder to its last two when deep, and names the archive at its top", () => {
        expect(entryWhere(entry('a.txt', { where: '' }), 'trip.zip')).toBe('trip.zip');
        expect(entryWhere(entry('a.txt', { where: 'Day 1/Notes' }), 'trip.zip')).toBe('Day 1/Notes');
        expect(entryWhere(entry('a.txt', { where: 'a/b/c/d' }), 'trip.zip')).toBe('…/c/d');
    });

    it("finds a row's path from its folder, or from a result's whole folder only", () => {
        expect(entryPath(entry('a.txt', { at: 'x/a.txt' }), false, 'y')).toBe('x/a.txt');
        expect(entryPath(entry('a.txt'), false, 'Day 1')).toBe('Day 1/a.txt');
        expect(entryPath(entry('a.txt'), false, '')).toBe('a.txt');
        expect(entryPath(entry('a.txt'), false, null)).toBeNull();
        expect(entryPath(entry('a.txt', { where: 'Day 1' }), true, 'other')).toBe('Day 1/a.txt');
        expect(entryPath(entry('a.txt', { where: '…/c/d' }), true, 'other')).toBeNull();
        expect(entryPath(entry('a.txt', { where: null }), true, 'other')).toBeNull();
    });

    it('gives the format views an entry as a file of its own, its path naming the archive and the entry', () => {
        expect(entryItem('Media/trip.zip', entry('notes.md'))).toEqual({
            name: 'notes.md',
            path: 'Media/trip.zip#10',
            kind: 'file',
            extension: '.md',
            size: 2048,
            modified: null,
        });
        expect(entryItem('Media/trip.zip', linkedEntry('docs/img/map.png')).path).toBe(
            'Media/trip.zip#at:docs/img/map.png',
        );
    });

    it('makes a file known by its path only from a link', () => {
        expect(linkedEntry('docs/img/map.png')).toEqual(
            expect.objectContaining({ kind: 'file', id: 0, name: 'map.png', at: 'docs/img/map.png' }),
        );
    });

    it('shows media by itself, a text in its format, and nothing in place for other files', () => {
        expect(filePlace('Media/trip.zip', entry('a.jpg', { media: 'image' }))).toBe('picture');
        expect(filePlace('Media/trip.zip', entry('clip.mp4', { media: 'video' }))).toBe('video');
        expect(filePlace('Media/trip.zip', entry('readme.txt'))).toEqual(expect.objectContaining({ id: 'prose' }));
        expect(filePlace('Media/trip.zip', entry('setup.exe'))).toBeNull();
    });
});
