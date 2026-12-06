import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LibraryItem } from '../../core/models/models';
import { ApiMock, item, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { PlaybackMarks } from '../../library/marks/playback-marks.service';
import { AudioPlayerComponent } from '../audio-player.component';
import { VideoPlayerComponent } from '../video-player.component';
import { isFinished } from './playback-reports';
import { readResumeMode, resumePosition, writeResumeMode } from './resume-choice';

/** The audio player stands for both: they share `MediaPlayback`. */
@Component({
    imports: [AudioPlayerComponent],
    template: `@if (shown()) {
        <sfe-audio-player src="api/v1/files/raw?path=song.mp3" name="song.mp3" [playbackOf]="file()" />
    }`,
})
class HostComponent {
    readonly shown = signal(true);
    readonly file = signal<LibraryItem | null>(null);
}

@Component({
    imports: [VideoPlayerComponent],
    template: `<sfe-video-player src="api/v1/files/raw?path=clip.webm" [playbackOf]="file()" />`,
})
class VideoHostComponent {
    readonly file = signal<LibraryItem | null>(null);
}

describe('Resuming and reporting playback', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<HostComponent>;
    const song = (playback: LibraryItem['playback'] = null) =>
        item('Music/song.mp3', { kind: 'audio', duration: 200, playback });

    const element = () => fixture.nativeElement as HTMLElement;
    const audio = () => element().querySelector('audio') as HTMLAudioElement;

    async function open(file: LibraryItem): Promise<void> {
        fixture = TestBed.createComponent(HostComponent);
        fixture.componentInstance.file.set(file);
        await settle();
    }

    /** The audio element as a browser would have it once its length is known. */
    function loaded(currentTime = 0): void {
        Object.defineProperty(audio(), 'duration', { value: 200, configurable: true });
        Object.defineProperty(audio(), 'readyState', { value: 4, configurable: true });
        audio().currentTime = currentTime;
        audio().dispatchEvent(new Event('loadedmetadata'));
    }

    beforeEach(async () => {
        localStorage.clear();
        vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        api = mockApi();
        api.reportPlayback.mockImplementation(async (report) => ({
            path: report.path,
            position: report.position,
            duration: report.duration ?? null,
            finished: Boolean(report.ended),
        }));
        api.reportPlaybackOnLeave.mockImplementation(() => undefined);
        TestBed.configureTestingModule({ providers: testProviders(api) });
        await loadConfig(api);
    });

    afterEach(() => vi.restoreAllMocks());

    it('goes on from where the file stopped, and offers to start over', async () => {
        await open(song({ position: 80, duration: 200, finished: false }));
        loaded();
        await settle();

        expect(audio().currentTime).toBe(80);
        expect(element().querySelector('.resume-offer')?.textContent).toContain('Playing from 1:20.');

        element().querySelector<HTMLButtonElement>('.resume-offer button')!.click();
        await settle();
        expect(audio().currentTime).toBe(0);
        expect(element().querySelector('.resume-offer')).toBeNull();
    });

    it('starts a video where it stopped, with the offer', async () => {
        const video = TestBed.createComponent(VideoHostComponent);
        video.componentInstance.file.set(
            item('Videos/clip.webm', { kind: 'video', playback: { position: 80, duration: 200, finished: false } }),
        );
        await settle();
        const element = video.nativeElement as HTMLElement;
        const media = element.querySelector('video')!;
        Object.defineProperty(media, 'duration', { value: 200, configurable: true });
        Object.defineProperty(media, 'videoWidth', { value: 640, configurable: true });
        media.dispatchEvent(new Event('loadedmetadata'));
        await settle();

        expect(media.currentTime).toBe(80);
        expect(element.querySelector('.resume-offer')?.textContent).toContain('Playing from 1:20.');
    });

    it('starts from the beginning when the browser says so, and for a file watched or hardly started', async () => {
        writeResumeMode('never');
        await open(song({ position: 80, duration: 200, finished: false }));
        loaded();
        expect(audio().currentTime).toBe(0);
        expect(readResumeMode()).toBe('never');

        expect(resumePosition({ position: 80, duration: 200, finished: true }, 'ask')).toBe(0);
        expect(resumePosition({ position: 4, duration: 200, finished: false }, 'always')).toBe(0);
        expect(resumePosition({ position: 80, duration: 200, finished: false }, 'always')).toBe(80);
    });

    it('resumes without the offer when the browser says always', async () => {
        writeResumeMode('always');
        await open(song({ position: 80, duration: 200, finished: false }));
        loaded();
        await settle();

        expect(audio().currentTime).toBe(80);
        expect(element().querySelector('.resume-offer')).toBeNull();
    });

    it('reports where it is when it pauses, at the end, and on leaving', async () => {
        await open(song());
        loaded(42);

        audio().dispatchEvent(new Event('pause'));
        await settle();
        expect(api.reportPlayback).toHaveBeenCalledWith({
            path: 'Music/song.mp3',
            position: 42,
            duration: 200,
            ended: false,
        });
        expect(TestBed.inject(PlaybackMarks).progress(song())).toBe(0.21);

        audio().currentTime = 200;
        audio().dispatchEvent(new Event('ended'));
        expect(api.reportPlayback).toHaveBeenLastCalledWith(expect.objectContaining({ position: 200, ended: true }));

        audio().currentTime = 120;
        fixture.componentInstance.shown.set(false);
        await settle();
        expect(api.reportPlaybackOnLeave).toHaveBeenCalledWith(expect.objectContaining({ position: 120 }));
    });

    it('reports nothing for a file it may not follow', async () => {
        await open(item('Music/song.mp3', { kind: 'file' }));
        loaded(42);
        audio().dispatchEvent(new Event('pause'));
        fixture.componentInstance.shown.set(false);
        await settle();

        expect(api.reportPlayback).not.toHaveBeenCalled();
        expect(api.reportPlaybackOnLeave).not.toHaveBeenCalled();
    });

    it('counts a file stopped near its end as watched, as the server does', () => {
        expect(isFinished(1150, 1200)).toBe(true);
        expect(isFinished(1100, 1200)).toBe(false);
        expect(isFinished(5, 20)).toBe(false);
        expect(isFinished(100, null)).toBe(false);
    });
});
