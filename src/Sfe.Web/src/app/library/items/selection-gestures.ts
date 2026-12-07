import { DestroyRef } from '@angular/core';
import { BandListing, RubberBand } from './rubber-band';
import { TouchRun } from './touch-run';

/**
 * The gestures selecting several items at once: a rectangle drawn with the mouse (`RubberBand`), a long press then a
 * slide with a finger (`TouchRun`). `ListingComponent` fetches them after its first render: they are a chunk of their
 * own, out of the first download (agents/docs/development/bundle-size.md).
 */
export function watchSelectionGestures(listing: BandListing, destroyRef: DestroyRef): void {
    new RubberBand(listing).attach(destroyRef);
    new TouchRun(listing).attach(destroyRef);
}
