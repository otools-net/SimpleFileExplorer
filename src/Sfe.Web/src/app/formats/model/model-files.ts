import { LibraryItem } from '../../core/models/models';
import { extensionOf } from '../file-extension';

/*
 * 3D models (agents/docs/features/model-viewer.md): glTF (`.gltf` with its files, or `.glb` in one), STL and OBJ,
 * shown by three.js in a chunk of its own. This file is in the initial bundle (formats.ts): it stays small.
 */

export type ModelKind = 'gltf' | 'glb' | 'stl' | 'obj';

export const MODEL_EXTENSIONS: ReadonlySet<string> = new Set<ModelKind>(['gltf', 'glb', 'stl', 'obj']);

/** A 3D model the viewer shows. */
export function isModel(item: LibraryItem): boolean {
    return item.kind === 'file' && MODEL_EXTENSIONS.has(extensionOf(item));
}

/** The kind of model `item` is, or null. */
export function modelKind(item: LibraryItem): ModelKind | null {
    return isModel(item) ? (extensionOf(item) as ModelKind) : null;
}
