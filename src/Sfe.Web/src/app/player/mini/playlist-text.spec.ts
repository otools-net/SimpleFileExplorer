import { LibraryItem } from '../../core/models/models';
import { entryTitle, playlistName, playlistText, relativePath } from './playlist-text';

const song = (path: string, more: Partial<LibraryItem> = {}): LibraryItem => ({
    name: path.split('/').pop()!,
    path,
    kind: 'audio',
    extension: 'mp3',
    size: 1,
    modified: null,
    ...more,
});

describe('playlist text', () => {
    it('writes paths from the playlist folder, with /', () => {
        expect(relativePath('Music/Lists', 'Music/Lists/a.mp3')).toBe('a.mp3');
        expect(relativePath('Music/Lists', 'Music/Rock/b.mp3')).toBe('../Rock/b.mp3');
        expect(relativePath('', 'Music/c.mp3')).toBe('Music/c.mp3');
        expect(relativePath('Music/Lists/Old', 'd.mp3')).toBe('../../../d.mp3');
        expect(relativePath('Music', 'Music/Music/e.mp3')).toBe('Music/e.mp3');
    });

    it('writes #EXTM3U and an #EXTINF line with the seconds and "artist - title" before each path', () => {
        const tagged = song('Music/Rock/One.mp3', {
            duration: 95.4,
            music: { title: 'One', artist: 'Ana' } as LibraryItem['music'],
        });
        const text = playlistText([tagged, song('Music/Lists/Two.mp3')], 'Music/Lists');
        expect(text).toBe('#EXTM3U\n#EXTINF:95,Ana - One\n../Rock/One.mp3\n#EXTINF:-1,Two\nTwo.mp3\n');
    });

    it('names an entry by its tags, else by its file name', () => {
        expect(entryTitle(song('a/Track 1.flac'))).toBe('Track 1');
        expect(entryTitle(song('a/x.mp3', { music: { title: 'Only title' } as LibraryItem['music'] }))).toBe(
            'Only title',
        );
    });

    it('gives a name typed the ending of a playlist', () => {
        expect(playlistName(' Evening ')).toBe('Evening.m3u8');
        expect(playlistName('Old.M3U')).toBe('Old.M3U');
        expect(playlistName('Mix.m3u8')).toBe('Mix.m3u8');
    });
});
