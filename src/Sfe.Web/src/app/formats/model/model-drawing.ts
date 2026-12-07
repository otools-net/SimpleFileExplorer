import { InjectionToken } from '@angular/core';
import type { ModelKind } from './model-files';

/** A model shown on a canvas (`model-scene.ts`). */
export interface ModelScene {
    /** The triangles of the model (its points for a cloud of points). */
    readonly triangles: number;
    /** Back to the view of the start: the whole model, framed. */
    reset(): void;
    /** Frees the canvas's drawing context and everything the model holds. */
    dispose(): void;
}

/** Draws a model on a canvas: `showModel` of `model-scene.ts`. */
export type DrawModel = (
    canvas: HTMLCanvasElement,
    kind: ModelKind,
    data: ArrayBuffer,
    files: ReadonlyMap<string, Blob>,
    background: string,
) => Promise<ModelScene>;

/** Loads the drawing of models (three.js, a chunk of its own) when a model is first shown; tests give a fake. */
export const MODEL_DRAWING = new InjectionToken<() => Promise<DrawModel>>('MODEL_DRAWING', {
    providedIn: 'root',
    factory: () => () => import('./model-scene').then((m) => m.showModel),
});
