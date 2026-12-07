import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LibraryItem } from '../../core/models/models';
import { VideoStream } from '../../core/config.service';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { ContextMenuComponent } from '../../menus/context-menu';
import { VideoPlayerComponent } from '../video-player.component';
import { chapterAt } from './player-tracks';
import { languageName } from './track-names';
import { VideoDetails } from './video-tracks.models';

@Component({
    imports: [VideoPlayerComponent, ContextMenuComponent],
    template: `<sfe-video-player
            src="api/v1/files/raw?path=film.mkv"
            [playbackOf]="file()"
            [stream]="stream()"
        /><sfe-context-menu />`,
})
class HostComponent {
    readonly file = signal<LibraryItem | null>(null);
    readonly stream = signal<VideoStream | null>(null);
}

/** The server's conversion, its address naming the position and the sound track. */
const STREAM: VideoStream = {
    always: false,
    url: (start, audio) => `api/v1/streaming/play?t=${start}&audio=${audio}`,
    probe: async () => ({ duration: 100, transcoded: true }),
};

const DETAILS: VideoDetails = {
    duration: 100,
    chapters: [
        { start: 0, end: 40, title: 'Opening' },
        { start: 40, end: 100, title: null },
    ],
    audio: [
        { index: 0, codec: 'ac3', language: 'eng', title: 'Original', channels: '5.1(side)', default: true },
        { index: 1, codec: 'aac', language: null, title: null, channels: null, default: false },
    ],
    subtitles: [
        { index: 0, codec: 'subrip', language: 'fre', title: null, default: false, forced: true, text: true },
        {
            index: 1,
            codec: 'hdmv_pgs_subtitle',
            language: 'ger',
            title: null,
            default: false,
            forced: false,
            text: false,
        },
    ],
    subtitleFiles: ['Films/film.srt'],
};

describe('A video’s chapters and tracks in the player', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<HostComponent>;
    const element = () => fixture.nativeElement as HTMLElement;
    const video = () => element().querySelector('video') as HTMLVideoElement;

    const menuEntries = () => [...document.querySelectorAll<HTMLElement>('.item-menu-entry')];

    async function open(file: LibraryItem | null, stream: VideoStream | null = null): Promise<void> {
        fixture = TestBed.createComponent(HostComponent);
        fixture.componentInstance.file.set(file);
        fixture.componentInstance.stream.set(stream);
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
        api.videoMarkers.mockResolvedValue([]);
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
        const entries = menuEntries();
        expect(entries.map((entry) => entry.textContent?.trim())).toEqual(['1. Opening', 'Chapter 2']);
        entries[1].click();
        await settle();
        expect(video().currentTime).toBe(40);
    });

    it('plays another sound track through the server’s conversion, from where the video is', async () => {
        await open(item('Films/film.mkv'));
        element().querySelector<HTMLButtonElement>('button[aria-label="Audio and subtitles"]')!.click();
        await settle();
        expect(menuEntries()[0].textContent?.trim()).toBe('Subtitles off'); // no sound tracks without a conversion
        element().querySelector<HTMLButtonElement>('button[aria-label="Audio and subtitles"]')!.click();

        await open(item('Films/film.mkv'), STREAM);
        video().currentTime = 12;
        element().querySelector<HTMLButtonElement>('button[aria-label="Audio and subtitles"]')!.click();
        await settle();
        const entries = menuEntries();
        expect(entries.map((entry) => entry.textContent?.trim()).slice(0, 2)).toEqual([
            'English · Original · 5.1(side)',
            'Sound track 2',
        ]);
        expect(entries[0].querySelector('use')?.getAttribute('href')).toContain('check');

        entries[1].click();
        await settle();
        expect(video().getAttribute('src')).toBe('api/v1/streaming/play?t=12&audio=1');
    });

    it('shows the subtitles chosen, moved with the conversion’s start', async () => {
        const cues: VTTCue[] = [];
        const track = {
            mode: 'disabled',
            get cues() {
                return cues;
            },
            addCue: (cue: VTTCue) => cues.push(cue),
            removeCue: (cue: VTTCue) => cues.splice(cues.indexOf(cue), 1),
        };
        HTMLMediaElement.prototype.addTextTrack = vi.fn(() => track as unknown as TextTrack);
        const fetched = vi.fn(async () => new Response('1\n00:00:41,000 --> 00:00:42,500\nBonjour\n'));
        vi.stubGlobal('fetch', fetched);
        await open(item('Films/film.mkv'));

        element().querySelector<HTMLButtonElement>('button[aria-label="Audio and subtitles"]')!.click();
        await settle();
        const entries = menuEntries();
        expect(entries.map((entry) => entry.textContent?.trim())).toEqual([
            'Subtitles off',
            'French · Forced',
            'film.srt',
        ]);
        entries[2].click();
        await vi.waitFor(() => expect(cues).toHaveLength(1));
        expect(fetched).toHaveBeenCalledWith(expect.stringContaining('Films/film.srt'), expect.anything());
        expect([cues[0].startTime, cues[0].endTime, cues[0].text, track.mode]).toEqual([
            41,
            42.5,
            'Bonjour',
            'showing',
        ]);

        element().querySelector<HTMLButtonElement>('button[aria-label="Audio and subtitles"]')!.click();
        await settle();
        menuEntries()[0].click();
        await settle();
        expect(cues).toHaveLength(0);
        vi.unstubAllGlobals();
        delete (HTMLMediaElement.prototype as Partial<HTMLMediaElement>).addTextTrack;
    });

    it('adds markers where the video is, shows them on the bar, and loops from A to B', async () => {
        api.videoMarkers.mockResolvedValue([{ id: 1, seconds: 70, label: null, shared: true, editable: false }]);
        api.addVideoMarker.mockImplementation(async (input) => ({ id: 2, ...input, editable: true }));
        await open(item('Films/film.mkv'));
        expect(element().querySelectorAll('.seek-marker.shared')).toHaveLength(1);

        video().currentTime = 25;
        element().querySelector<HTMLButtonElement>('.player-markers-button')!.click();
        await settle();
        const panel = element().querySelector<HTMLElement>('sfe-marker-panel')!;
        const name = panel.querySelector<HTMLInputElement>('input')!;
        name.value = 'The storm';
        name.dispatchEvent(new Event('input'));
        [...panel.querySelectorAll<HTMLButtonElement>('button')]
            .find((b) => b.textContent?.includes('Add for me'))!
            .click();
        await settle();
        expect(api.addVideoMarker).toHaveBeenCalledWith({
            path: 'Films/film.mkv',
            seconds: 25,
            label: 'The storm',
            shared: false,
        });
        const listed = [...panel.querySelectorAll('.marker-go span')].map((span) => span.textContent);
        expect(listed).toEqual(['0:25 · The storm', '1:10']);

        const loopButton = (text: string) =>
            [...panel.querySelectorAll<HTMLButtonElement>('.marker-loop button')].find(
                (b) => b.textContent?.trim() === text,
            )!;
        video().currentTime = 10;
        loopButton('A').click();
        video().currentTime = 20;
        loopButton('B').click();
        await settle();
        expect(element().querySelector('.seek-loop')).not.toBeNull();
        video().currentTime = 20.3;
        video().dispatchEvent(new Event('timeupdate'));
        expect(video().currentTime).toBe(10);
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
