import { playMotion } from './motion-hover';

describe('playMotion', () => {
    it('adds a muted, looping video under the marks, shown once it can play, and takes it away', () => {
        const container = document.createElement('div');
        const marks = container.appendChild(document.createElement('span'));
        marks.className = 'preview-marks';
        const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);

        const stop = playMotion(container, '/api/v1/files/raw/IMG_2.MOV');
        const video = container.querySelector('video')!;
        expect(video.muted).toBe(true);
        expect(video.loop).toBe(true);
        expect(video.hidden).toBe(true);
        expect(video.nextElementSibling?.nextElementSibling).toBe(marks);

        video.dispatchEvent(new Event('canplay'));
        expect(video.hidden).toBe(false);
        expect(play).toHaveBeenCalled();
        expect(container.querySelector('.animated-hover-loading')).toBeNull();

        stop();
        expect(container.querySelector('video')).toBeNull();
        expect(video.getAttribute('src')).toBeNull();
        play.mockRestore();
    });

    it('leaves the picture as it is when the browser cannot play the video', () => {
        const container = document.createElement('div');
        playMotion(container, '/api/v1/files/raw/IMG_2.MOV');
        container.querySelector('video')!.dispatchEvent(new Event('error'));
        expect(container.children).toHaveLength(0);
    });
});
