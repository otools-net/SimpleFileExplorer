import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { settle } from '../../testing/fakes';
import { VideoPlayerComponent } from './video-player.component';

// The player's box takes the video's shape (PlayerShape), so that a tall video isn't a small black box while it loads.
describe('VideoPlayerComponent shape', () => {
    @Component({
        imports: [VideoPlayerComponent],
        template: `<sfe-video-player src="api/v1/files/raw?path=clip.webm" />`,
    })
    class Host {}

    beforeEach(() => {
        // jsdom doesn't play media.
        vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
        vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
        vi.spyOn(HTMLMediaElement.prototype, 'load').mockImplementation(() => {});
    });

    afterEach(() => {
        TestBed.resetTestingModule(); // destroys the player while the media methods are still stubbed
        vi.restoreAllMocks();
    });

    it("gives its box the video's shape once read, kept while it loads again", async () => {
        const fixture = TestBed.createComponent(Host);
        await settle();
        const host = fixture.nativeElement.querySelector('sfe-video-player') as HTMLElement;
        const video = host.querySelector('video')!;
        expect(host.classList).not.toContain('shaped');

        Object.defineProperty(video, 'videoWidth', { configurable: true, value: 1080 });
        Object.defineProperty(video, 'videoHeight', { configurable: true, value: 1920 });
        video.dispatchEvent(new Event('loadedmetadata'));
        await settle();
        expect(host.classList).toContain('shaped');
        expect(host.style.getPropertyValue('--video-w')).toBe('1080');
        expect(host.style.getPropertyValue('--video-h')).toBe('1920');

        // A jump: the video loads again and reads no size meanwhile; the box keeps the shape.
        Object.defineProperty(video, 'videoWidth', { configurable: true, value: 0 });
        video.dispatchEvent(new Event('waiting'));
        await settle();
        expect(host.classList).toContain('shaped');
    });
});
