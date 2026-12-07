// The 3D model samples (model-viewer.md), written by make-formats.mjs into tests/samples/formats/: small but valid
// files of each kind the viewer reads. Written from the specifications (Khronos glTF 2.0, the STL and Wavefront OBJ
// formats as their programs write them), not by any 3D program; byte-identical at each run for the same picture.
//
//   cube.glb     a cube with a colour per face, in one binary file (its buffer inside)
//   crate.gltf   a cube with a picture on each face, its buffer and picture beside it: crate.bin, crate.png
//   pyramid.stl  a square pyramid, binary STL (6 triangles)
//   pyramid.obj  the same pyramid, as text

/** The samples, as `{ name, bytes }`, around `png` (the crate's picture: PNG bytes). */
export function modelSamples(png) {
    const crate = crateGltf(png);
    return [
        { name: 'cube.glb', bytes: cubeGlb() },
        { name: 'crate.gltf', bytes: crate.gltf },
        { name: 'crate.bin', bytes: crate.bin },
        { name: 'crate.png', bytes: png },
        { name: 'pyramid.stl', bytes: pyramidStl() },
        { name: 'pyramid.obj', bytes: Buffer.from(pyramidObj(), 'utf8') },
    ];
}

const FLOAT = 5126, UNSIGNED_SHORT = 5123, ARRAY_BUFFER = 34962, ELEMENT_ARRAY_BUFFER = 34963;

/** The six faces of a unit cube around the origin: normal, and the four corners (counter-clockwise from outside). */
const FACES = [
    [[1, 0, 0], [[1, -1, 1], [1, -1, -1], [1, 1, -1], [1, 1, 1]]],
    [[-1, 0, 0], [[-1, -1, -1], [-1, -1, 1], [-1, 1, 1], [-1, 1, -1]]],
    [[0, 1, 0], [[-1, 1, 1], [1, 1, 1], [1, 1, -1], [-1, 1, -1]]],
    [[0, -1, 0], [[-1, -1, -1], [1, -1, -1], [1, -1, 1], [-1, -1, 1]]],
    [[0, 0, 1], [[-1, -1, 1], [1, -1, 1], [1, 1, 1], [-1, 1, 1]]],
    [[0, 0, -1], [[1, -1, -1], [-1, -1, -1], [-1, 1, -1], [1, 1, -1]]],
];
const FACE_COLOURS = [[0.85, 0.3, 0.25, 1], [0.95, 0.65, 0.2, 1], [0.35, 0.7, 0.35, 1], [0.3, 0.55, 0.85, 1],
    [0.6, 0.4, 0.8, 1], [0.9, 0.9, 0.9, 1]];

/** The cube's vertex attributes and its triangles, as typed arrays. */
function cube() {
    const positions = [], normals = [], colours = [], uvs = [], indices = [];
    FACES.forEach(([normal, corners], face) => {
        const first = face * 4;
        corners.forEach((corner, i) => {
            positions.push(...corner.map(v => v / 2));
            normals.push(...normal);
            colours.push(...FACE_COLOURS[face]);
            uvs.push(i === 1 || i === 2 ? 1 : 0, i >= 2 ? 0 : 1);
        });
        indices.push(first, first + 1, first + 2, first, first + 2, first + 3);
    });
    return {
        positions: new Float32Array(positions), normals: new Float32Array(normals), colours: new Float32Array(colours),
        uvs: new Float32Array(uvs), indices: new Uint16Array(indices),
    };
}

/** One buffer holding `arrays` one after the other (each at a multiple of 4), with a bufferView and accessor each. */
function packed(arrays) {
    const views = [], accessors = [], parts = [];
    let offset = 0;
    for (const { data, type, count, target, min, max } of arrays) {
        const bytes = Buffer.from(data.buffer, data.byteOffset, data.byteLength);
        const padding = (4 - (bytes.length % 4)) % 4;
        views.push({ buffer: 0, byteOffset: offset, byteLength: bytes.length, target });
        accessors.push({
            bufferView: views.length - 1, componentType: data instanceof Uint16Array ? UNSIGNED_SHORT : FLOAT,
            count, type, ...(min ? { min, max } : {}),
        });
        parts.push(bytes, Buffer.alloc(padding));
        offset += bytes.length + padding;
    }
    return { views, accessors, bin: Buffer.concat(parts) };
}

/** The cube's accessors: 0 position, 1 normal, 2 indices, then `extra` (colour or texture coordinates). */
function cubeBuffers(extra) {
    const c = cube();
    return packed([
        { data: c.positions, type: 'VEC3', count: 24, target: ARRAY_BUFFER, min: [-0.5, -0.5, -0.5], max: [0.5, 0.5, 0.5] },
        { data: c.normals, type: 'VEC3', count: 24, target: ARRAY_BUFFER },
        { data: c.indices, type: 'SCALAR', count: 36, target: ELEMENT_ARRAY_BUFFER },
        extra === 'colour'
            ? { data: c.colours, type: 'VEC4', count: 24, target: ARRAY_BUFFER }
            : { data: c.uvs, type: 'VEC2', count: 24, target: ARRAY_BUFFER },
    ]);
}

function gltfDocument({ views, accessors }, buffer, attributes, material, extra = {}) {
    return {
        asset: { version: '2.0', generator: 'SFE make-models.mjs' },
        scene: 0,
        scenes: [{ nodes: [0] }],
        nodes: [{ mesh: 0 }],
        meshes: [{ primitives: [{ attributes: { POSITION: 0, NORMAL: 1, ...attributes }, indices: 2, material: 0 }] }],
        materials: [material],
        buffers: [buffer],
        bufferViews: views,
        accessors,
        ...extra,
    };
}

function cubeGlb() {
    const buffers = cubeBuffers('colour');
    const json = gltfDocument(buffers, { byteLength: buffers.bin.length }, { COLOR_0: 3 },
        { pbrMetallicRoughness: { metallicFactor: 0, roughnessFactor: 0.6 } });
    const text = Buffer.from(JSON.stringify(json), 'utf8');
    const jsonChunk = Buffer.concat([text, Buffer.alloc((4 - (text.length % 4)) % 4, 0x20)]);
    const total = 12 + 8 + jsonChunk.length + 8 + buffers.bin.length;
    return Buffer.concat([
        u32s(0x46546c67, 2, total),
        u32s(jsonChunk.length, 0x4e4f534a), jsonChunk,
        u32s(buffers.bin.length, 0x004e4942), buffers.bin,
    ]);
}

function crateGltf(png) {
    const buffers = cubeBuffers('uv');
    const json = gltfDocument(buffers, { uri: 'crate.bin', byteLength: buffers.bin.length }, { TEXCOORD_0: 3 },
        { pbrMetallicRoughness: { baseColorTexture: { index: 0 }, metallicFactor: 0, roughnessFactor: 0.8 } },
        { textures: [{ source: 0, sampler: 0 }], samplers: [{}], images: [{ uri: 'crate.png', mimeType: 'image/png' }] });
    if (!png.subarray(1, 4).equals(Buffer.from('PNG')))
        throw new Error('the crate needs a PNG picture');
    return { gltf: Buffer.from(JSON.stringify(json, null, 2) + '\n', 'utf8'), bin: buffers.bin };
}

/** A square pyramid, base 1 × 1, height 0.8: its corners, and its triangles counter-clockwise from outside. */
const PYRAMID = {
    points: [[-0.5, 0, -0.5], [0.5, 0, -0.5], [0.5, 0, 0.5], [-0.5, 0, 0.5], [0, 0.8, 0]],
    triangles: [[0, 1, 2], [0, 2, 3], [3, 2, 4], [2, 1, 4], [1, 0, 4], [0, 3, 4]],
};

function normalOf([a, b, c]) {
    const [p, q, r] = [a, b, c].map(i => PYRAMID.points[i]);
    const u = q.map((v, i) => v - p[i]), w = r.map((v, i) => v - p[i]);
    const n = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]];
    const length = Math.hypot(...n);
    return n.map(v => v / length);
}

function pyramidStl() {
    // 80-byte header, the triangle count, then per triangle: normal, three corners (float32), two bytes of attributes.
    const header = Buffer.alloc(80);
    header.write('SFE sample pyramid (make-models.mjs)', 'ascii');
    const triangles = PYRAMID.triangles.map(triangle => {
        const body = Buffer.alloc(50);
        [normalOf(triangle), ...triangle.map(i => PYRAMID.points[i])].flat()
            .forEach((value, i) => body.writeFloatLE(value, i * 4));
        return body;
    });
    return Buffer.concat([header, u32s(triangles.length), ...triangles]);
}

function pyramidObj() {
    const lines = ['# SFE sample pyramid (make-models.mjs)', 'o pyramid'];
    for (const [x, y, z] of PYRAMID.points) lines.push(`v ${x} ${y} ${z}`);
    for (const triangle of PYRAMID.triangles) lines.push(`f ${triangle.map(i => i + 1).join(' ')}`);
    return lines.join('\n') + '\n';
}

/** Little-endian 32-bit numbers. */
function u32s(...values) {
    const bytes = Buffer.alloc(values.length * 4);
    values.forEach((value, i) => bytes.writeUInt32LE(value >>> 0, i * 4));
    return bytes;
}
