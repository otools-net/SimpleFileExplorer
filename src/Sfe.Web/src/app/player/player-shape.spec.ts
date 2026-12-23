import { signal } from '@angular/core';
import { LibraryItem } from '../core/models/models';
import { PlayerShape } from './player-shape';

describe('PlayerShape', () => {
    const file = (width?: number, height?: number) =>
        ({ path: 'v.mp4', name: 'v.mp4', kind: 'video', size: 1, modified: '', width, height }) as LibraryItem;
    const video = (videoWidth: number, videoHeight: number) => ({ videoWidth, videoHeight }) as HTMLVideoElement;

    it("takes the index's shape before the video loads, a phone's upright video too", () => {
        const shape = new PlayerShape(() => file(1080, 1920));
        expect(shape.size()).toEqual({ width: 1080, height: 1920 });
        // A conversion read smaller later changes nothing: the box keeps the file's shape.
        shape.loaded(video(360, 640));
        expect(shape.size()).toEqual({ width: 1080, height: 1920 });
    });

    it('keeps what the browser read the first time through later loads, when the index has nothing', () => {
        const item = signal<LibraryItem | null>(null);
        const shape = new PlayerShape(item);
        expect(shape.size()).toBeNull();
        shape.loaded(video(0, 0));
        expect(shape.size()).toBeNull();
        shape.loaded(video(1920, 1080));
        // A jump in a conversion loads a new address: the browser knows no size until it has read it again.
        shape.loaded(video(0, 0));
        shape.loaded(video(640, 360));
        expect(shape.size()).toEqual({ width: 1920, height: 1080 });
        item.set(file(0, 0));
        expect(shape.size()).toEqual({ width: 1920, height: 1080 });
    });
});
