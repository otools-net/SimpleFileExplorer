import { DestroyRef } from '@angular/core';
import { PinchState, Size } from './picture-zoom';

/**
 * Two fingers on `stage` call `onPinch` (@use-gesture's `PinchGesture`, not on the wheel: Ctrl+wheel stays the
 * browser's zoom) until `destroyRef` ends. @use-gesture (~25 kB) is loaded by `import()` when the stage is first
 * rendered, so it stays out of the first download (bundle-size.md); no finger reaches the stage before it is there.
 */
export function bindPinch(
    stage: HTMLElement,
    onPinch: (state: PinchState) => Size | undefined,
    destroyRef: DestroyRef,
): void {
    let stop: (() => void) | undefined;
    let destroyed = false;
    destroyRef.onDestroy(() => {
        destroyed = true;
        stop?.();
    });
    void import('@use-gesture/vanilla').then(({ PinchGesture }) => {
        if (destroyed) return;
        const pinch = new PinchGesture(stage, onPinch, { pinchOnWheel: false });
        stop = () => pinch.destroy();
    });
}
