import {
    dataUriBytes,
    externalUris,
    gltfJson,
    loadResources,
    MAX_RESOURCE_BYTES,
    MAX_RESOURCES,
    ModelProblem,
    readAtMost,
    resourcePath,
} from './model-resources';

/** A `.glb` holding `json` (and no binary chunk). */
function glb(json: unknown): ArrayBuffer {
    const text = new TextEncoder().encode(JSON.stringify(json).padEnd(Math.ceil(JSON.stringify(json).length / 4) * 4));
    const bytes = new Uint8Array(20 + text.length);
    const view = new DataView(bytes.buffer);
    view.setUint32(0, 0x46546c67, true);
    view.setUint32(4, 2, true);
    view.setUint32(8, bytes.length, true);
    view.setUint32(12, text.length, true);
    view.setUint32(16, 0x4e4f534a, true);
    bytes.set(text, 20);
    return bytes.buffer;
}

async function problemOf(promise: Promise<unknown>): Promise<ModelProblem> {
    try {
        await promise;
    } catch (error) {
        if (error instanceof ModelProblem) return error;
        throw error;
    }
    throw new Error('no problem');
}

describe('model resources', () => {
    afterEach(() => vi.restoreAllMocks());

    it('reads the JSON of a .gltf and of a .glb, and refuses what is neither', () => {
        const json = { asset: { version: '2.0' }, buffers: [{ uri: 'scene.bin' }] };
        expect(gltfJson(new TextEncoder().encode(JSON.stringify(json)).buffer as ArrayBuffer, false)).toEqual(json);
        expect(gltfJson(glb(json), true)).toEqual(json);
        expect(() => gltfJson(new ArrayBuffer(8), true)).toThrow(ModelProblem);
        expect(() => gltfJson(new TextEncoder().encode('{nope').buffer as ArrayBuffer, false)).toThrow(ModelProblem);
    });

    it('lists the files a model names, once each, not those it holds', () => {
        const json = {
            buffers: [{ uri: 'scene.bin' }, { uri: 'data:application/octet-stream;base64,AAAA' }, { byteLength: 4 }],
            images: [{ uri: 'textures/wood.png' }, { uri: 'scene.bin' }, { bufferView: 2 }],
        };
        expect(externalUris(json)).toEqual(['scene.bin', 'textures/wood.png']);
        expect(externalUris(null)).toEqual([]);
        expect(externalUris({ buffers: 'nope' })).toEqual([]);
    });

    it('finds the files inside the model folder only', () => {
        expect(resourcePath('Models/Boat/boat.gltf', 'boat.bin')).toBe('Models/Boat/boat.bin');
        expect(resourcePath('Models/Boat/boat.gltf', 'textures/sail%20cloth.png')).toBe(
            'Models/Boat/textures/sail cloth.png',
        );
        expect(resourcePath('Models/Boat/boat.gltf', './boat.bin')).toBe('Models/Boat/boat.bin');
        expect(resourcePath('boat.gltf', 'boat.bin')).toBe('boat.bin');
        for (const uri of [
            '../secret.bin',
            'textures/../../secret.bin',
            '%2E%2E/secret.bin',
            '/etc/passwd',
            '//example.com/x.bin',
            'https://example.com/x.bin',
            'file:///c:/x.bin',
            'blob:http://nas/1',
            'C:/x.bin',
            'a\\..\\b.bin',
            'a%00.bin',
            'a%5C..%5Cb.bin',
            'x.bin?y',
            'x.bin#y',
            'a//b.bin',
            '%E0%A4%A',
            '.',
        ])
            expect(resourcePath('Models/Boat/boat.gltf', uri), uri).toBeNull();
    });

    it('loads the files through the address given, by their names in the model', async () => {
        vi.spyOn(globalThis, 'fetch').mockImplementation(() => Promise.resolve(new Response('1234')));

        const files = await loadResources(
            'Models/boat.gltf',
            ['boat.bin', 'wood.png'],
            (path) => `/raw/${path}`,
            new AbortController().signal,
        );

        expect(fetch).toHaveBeenCalledWith(
            '/raw/Models/boat.bin',
            expect.objectContaining({ credentials: 'same-origin' }),
        );
        expect([...files.keys()]).toEqual(['boat.bin', 'wood.png']);
        expect(await files.get('boat.bin')!.text()).toBe('1234');
    });

    it('reads the bytes a model holds as data: addresses', () => {
        const bytes = (uri: string) => {
            const data = dataUriBytes(uri);
            return data && [...new Uint8Array(data)];
        };
        expect(bytes('data:application/octet-stream;base64,AQID')).toEqual([1, 2, 3]);
        expect(bytes('data:,a%20b')).toEqual([97, 32, 98]);
        expect(bytes('data:;base64,***')).toBeNull();
        expect(bytes('blob:http://nas/1')).toBeNull();
    });

    it('refuses a file outside the folder before loading anything, and says which', async () => {
        vi.spyOn(globalThis, 'fetch');
        const problem = await problemOf(
            loadResources('m/a.gltf', ['a.bin', '../b.bin'], (p) => p, new AbortController().signal),
        );

        expect(problem.kind).toBe('outside');
        expect(problem.uri).toBe('../b.bin');
        expect(fetch).not.toHaveBeenCalled();
    });

    it('says which file is missing, and refuses too many files', async () => {
        vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response('', { status: 404 }));
        const missing = await problemOf(loadResources('a.gltf', ['gone.bin'], (p) => p, new AbortController().signal));
        expect([missing.kind, missing.uri]).toEqual(['missing', 'gone.bin']);

        const uris = Array.from({ length: MAX_RESOURCES + 1 }, (_, i) => `${i}.bin`);
        expect((await problemOf(loadResources('a.gltf', uris, (p) => p, new AbortController().signal))).kind).toBe(
            'many',
        );
    });

    it('stops reading past the limit', async () => {
        expect(await readAtMost(new Response('12345'), 5)).not.toBeNull();
        expect(await readAtMost(new Response('123456'), 5)).toBeNull();
        const declared = new Response('1', { headers: { 'Content-Length': String(MAX_RESOURCE_BYTES + 1) } });
        expect(await readAtMost(declared, MAX_RESOURCE_BYTES)).toBeNull();
    });
});
