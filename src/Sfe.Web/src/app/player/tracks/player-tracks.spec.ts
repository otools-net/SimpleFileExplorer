import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LibraryItem } from '../../core/models/models';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ContextMenuComponent } from '../../menus/context-menu';
import { VideoPlayerComponent } from '../video-player.component';
import { chapterAt } from './player-tracks';
import { languageName } from './track-names';
import { VideoDetails } from './video-tracks.models';

@Component({
    imports: [VideoPlayerComponent, ContextMenuComponent],
    template: `<sfe-video-player src="api/v1/files/raw?path=film.mkv" [playbackOf]="file()" /><sfe-context-menu />`,
})
class HostComponent {
    readonly file = signal<LibraryItem | null>(null);
}

const DETAILS: VideoDetails = {
    duration: 100,
    chapters: [
        { start: 0, end: 40, title: 'Opening' },
        { start: 40, end: 100, title: null },
    ],
    audio: [],
    subtitles: [],
    subtitleFiles: [],
};

describe('A video’s chapters in the player', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<HostComponent>;
    const element = () => fixture.nativeElement as HTMLElement;
    const video = () => element().querySelector('video') as HTMLVideoElement;

    async function open(file: LibraryItem | null): Promise<void> {
        fixture = TestBed.createComponent(HostComponent);
        fixture.componentInstance.file.set(file);
        await settle();
        Object.defineProperty(video(), 'duration', { value: 100, configurable: true });
        video().dispatchEvent(new Event('durationchange'));
        await settle();
    }

    beforeEach(async () => {
        vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
        api = mockApi();
        api.videoTracks.mockResolvedValue(DETAILS);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
    });

    afterEach(() => {
        TestBed.resetTestingModule();
        vi.restoreAllMocks();
    });

    it('marks where each chapter starts on the seek bar and lists them to jump to', async () => {
        await open(item('Films/film.mkv'));
        expect(api.videoTracks).toHaveBeenCalledWith('Films/film.mkv', expect.any(AbortSignal));
        const marks = [...element().querySelectorAll<HTMLElement>('.seek-chapter')];
        expect(marks.map((mark) => mark.style.getPropertyValue('--at'))).toEqual(['0.4']);

        element().querySelector<HTMLButtonElement>('button[aria-label="Chapters"]')!.click();
        await settle();
        const entries = [...document.querySelectorAll<HTMLElement>('.item-menu-entry')];
        expect(entries.map((entry) => entry.textContent?.trim())).toEqual(['1. Opening', 'Chapter 2']);
        entries[1].click();
        await settle();
        expect(video().currentTime).toBe(40);
    });

    it('asks nothing for a video outside the library', async () => {
        await open(null);
        expect(api.videoTracks).not.toHaveBeenCalled();
        expect(element().querySelector('button[aria-label="Chapters"]')).toBeNull();
    });

    it('finds the chapter playing, and names the languages of tracks', () => {
        expect(chapterAt(DETAILS.chapters, 39.9)?.title).toBe('Opening');
        expect(chapterAt(DETAILS.chapters, 40)?.title).toBeNull();
        expect(chapterAt([{ start: 5, end: 9, title: 'Late' }], 1)).toBeNull();
        expect(languageName('fre')).toBe('French');
        expect(languageName('eng')).toBe('English');
        expect(languageName('qqq')).toBe('qqq');
        expect(languageName(null)).toBeNull();
    });
});
