/*
 * The files a glTF model names besides itself (agents/docs/features/model-viewer.md): its buffers and pictures. Only
 * those inside the model's own folder are loaded, by SFE (through the same file route as the model, with the user's
 * rights), never an address of another site; three.js then reads them from what SFE loaded (`model-scene.ts`).
 */

/** The largest model file read (it is read whole in the browser). */
export const MAX_MODEL_BYTES = 64 * 1024 * 1024;
/** The most bytes of the files a glTF model names, all together. */
export const MAX_RESOURCE_BYTES = 128 * 1024 * 1024;
/** The most files a glTF model may name. */
export const MAX_RESOURCES = 256;

/** Why a model could not be shown: the view says it in a sentence. */
export class ModelProblem extends Error {
    constructor(
        /**
         * `size`: the model is too large; `outside`, `missing`, `large`, `many`: the files it names are outside its
         * folder, not found, too large or too many; `unreadable`: not a model SFE reads; `webgl`: no 3D drawing.
         */
        readonly kind: 'size' | 'outside' | 'missing' | 'large' | 'many' | 'unreadable' | 'webgl',
        /** The file concerned, as the model names it. */
        readonly uri = '',
    ) {
        super(`${kind} ${uri}`);
    }
}

/** glTF's binary container: "glTF", version 2, then chunks (the first is the JSON). */
const GLB_MAGIC = 0x46546c67;
const JSON_CHUNK = 0x4e4f534a;

/** The JSON part of a glTF model: the text of a `.gltf`, the first chunk of a `.glb`. */
export function gltfJson(data: ArrayBuffer, binary: boolean): unknown {
    let text: Uint8Array;
    if (binary) {
        const view = new DataView(data);
        if (data.byteLength < 20 || view.getUint32(0, true) !== GLB_MAGIC || view.getUint32(16, true) !== JSON_CHUNK)
            throw new ModelProblem('unreadable');
        const length = view.getUint32(12, true);
        if (20 + length > data.byteLength) throw new ModelProblem('unreadable');
        text = new Uint8Array(data, 20, length);
    } else {
        text = new Uint8Array(data);
    }
    try {
        return JSON.parse(new TextDecoder().decode(text));
    } catch {
        throw new ModelProblem('unreadable');
    }
}

/** The addresses of the files a glTF model names (buffers, pictures), except those held in it (`data:`). */
export function externalUris(json: unknown): string[] {
    const uris = new Set<string>();
    const root = (json ?? {}) as { buffers?: unknown; images?: unknown };
    for (const list of [root.buffers, root.images]) {
        if (!Array.isArray(list)) continue;
        for (const entry of list as { uri?: unknown }[]) {
            const uri = entry?.uri;
            if (typeof uri === 'string' && uri !== '' && !/^data:/i.test(uri)) uris.add(uri);
        }
    }
    return [...uris];
}

/**
 * The path, in the library, of the file a model at `modelPath` names as `uri`; null when that file is not inside the
 * model's folder (an address of another site, an absolute path, `..`) or the name can't be read.
 */
export function resourcePath(modelPath: string, uri: string): string | null {
    // A scheme (http:, file:, blob:…), a path from the root or another host (`/`, `//`), a query or a fragment.
    if (/^[a-z][a-z0-9+.-]*:/i.test(uri) || /^[/\\]/.test(uri) || /[?#]/.test(uri)) return null;
    const parts: string[] = [];
    for (const raw of uri.split('/')) {
        let part: string;
        try {
            part = decodeURIComponent(raw);
        } catch {
            return null;
        }
        if (part === '.') continue;
        if (part === '' || part === '..' || /[\\\u0000-\u001f]/.test(part)) return null;
        parts.push(part);
    }
    if (!parts.length) return null;
    const slash = modelPath.lastIndexOf('/');
    const folder = slash >= 0 ? modelPath.slice(0, slash + 1) : '';
    return folder + parts.join('/');
}

/**
 * Loads the files a glTF model names, through `address` (the file route of a path), by their names in the model.
 * Throws a `ModelProblem` for a file outside the folder (before loading any), one not found, or too much in all.
 */
export async function loadResources(
    modelPath: string,
    uris: readonly string[],
    address: (path: string) => string,
    signal: AbortSignal,
): Promise<Map<string, Blob>> {
    if (uris.length > MAX_RESOURCES) throw new ModelProblem('many');
    const paths = uris.map((uri) => {
        const path = resourcePath(modelPath, uri);
        if (path === null) throw new ModelProblem('outside', uri);
        return path;
    });
    const files = new Map<string, Blob>();
    let total = 0;
    for (const [i, uri] of uris.entries()) {
        const response = await fetch(address(paths[i]), { signal, credentials: 'same-origin' });
        if (!response.ok) throw new ModelProblem('missing', uri);
        const blob = await readAtMost(response, MAX_RESOURCE_BYTES - total);
        if (!blob) throw new ModelProblem('large', uri);
        total += blob.size;
        files.set(uri, blob);
    }
    return files;
}

/** The bytes of a `data:` address (base64 or percent-encoded), read here: the page's policy refuses to fetch one. */
export function dataUriBytes(uri: string): ArrayBuffer | null {
    const match = /^data:([^,]*),(.*)$/is.exec(uri);
    if (!match) return null;
    try {
        if (/;base64$/i.test(match[1])) {
            const text = atob(match[2].replace(/\s/g, ''));
            return Uint8Array.from(text, (c) => c.charCodeAt(0)).buffer;
        }
        return new TextEncoder().encode(decodeURIComponent(match[2])).buffer as ArrayBuffer;
    } catch {
        return null;
    }
}

/** The response's body, or null when it holds more than `limit` bytes (stopped there). */
export async function readAtMost(response: Response, limit: number): Promise<Blob | null> {
    const declared = Number(response.headers.get('Content-Length') ?? NaN);
    if (declared > limit) return null;
    if (!response.body) {
        const blob = await response.blob();
        return blob.size > limit ? null : blob;
    }
    const reader = response.body.getReader();
    const chunks: Uint8Array[] = [];
    let size = 0;
    for (;;) {
        const { done, value } = await reader.read();
        if (done) break;
        size += value.byteLength;
        if (size > limit) {
            await reader.cancel();
            return null;
        }
        chunks.push(value);
    }
    return new Blob(chunks as BlobPart[]);
}
