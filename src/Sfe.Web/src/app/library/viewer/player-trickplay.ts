import { effect, Signal, untracked } from '@angular/core';
import { Urls } from '../../core/config.service';
import { LibraryItem } from '../../core/models/models';
import type { VideoPlayerComponent } from '../../player/video-player.component';
import { TrickplayMarksService } from '../../trickplay/trickplay-marks.service';

/**
 * Scrub previews once the trickplay of the video shown is there, if the player is still showing it (an effect: called
 * while the viewer is made).
 */
export function useTrickplay(
    player: Signal<VideoPlayerComponent | undefined>,
    item: Signal<LibraryItem | null>,
    marks: TrickplayMarksService,
    links: () => Urls,
): void {
    effect(() => {
        const shown = player();
        const video = untracked(() => item());
        if (!shown || video?.kind !== 'video') return;
        untracked(() => {
            void marks
                .load(video.path, () => player() === shown)
                .then((trickplay) => {
                    if (trickplay && player() === shown)
                        shown.setTrickplay(trickplay, (index) =>
                            links().trickplaySheet(video.path, index, trickplay.version),
                        );
                });
        });
    });
}
