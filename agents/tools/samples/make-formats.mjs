// Makes the picture format samples (tests/samples/formats/): HEIC pictures (one coded picture, and a 2×2 grid of
// tiles turned a quarter) and a DNG camera RAW with its embedded JPEG preview, for HeifPictureTests and
// RawPreviewTests, and the pairs that the listing shows as one tile (picture-stacks.md): IMG_0001.DNG + .JPG, a
// Live Photo IMG_0002.HEIC + .MOV (an MP4 under the iPhone's name). Written from the specifications (HEIF ISO/IEC
// 23008-12, ISOBMFF ISO/IEC 14496-12, HEVC file format ISO/IEC 14496-15, TIFF 6.0, DNG 1.4), not by any other
// program; the HEVC pictures inside the HEICs are encoded by ffmpeg's libx265 (media.json). Byte-identical at each
// run for the same inputs.
//
//   node agents/tools/samples/make-formats.mjs <output folder> <media folder>
//
// Inputs (made by ffmpeg from tests/samples/media.json): heic-still-64x48.hevc (one picture), heic-tiles-64x48.hevc
// (the four tiles of a 128×96 test pattern, as untile=2x2 cuts it), testsrc-160x120.jpg (the DNG's preview),
// testsrc-1s-320x180.mp4 (the Live Photo's video), testsrc-64x48-still.png (the OpenDocument thumbnails, the 3D
// crate's picture); the office documents come from make-office.mjs, the 3D models from make-models.mjs, the design
// files (PSD, PSB, AI, EPS, SVG) from make-design.mjs.
// update-samples.mjs runs this when it or its inputs change (fingerprint in the lock file).
import fs from 'node:fs';
import path from 'node:path';
import { writeZip } from '../docs-screenshots/make-zip.mjs';
import { designSamples } from './make-design.mjs';
import { modelSamples } from './make-models.mjs';
import { officeSamples } from './make-office.mjs';

const [output, media] = process.argv.slice(2);
if (!output || !media)
    throw new Error('usage: make-formats.mjs <output folder> <media folder>');
fs.mkdirSync(output, { recursive: true });

const ASCII = 2, SHORT = 3, LONG = 4, BYTE = 1;

// ---------- HEIC ----------

const still = hevcStream(fs.readFileSync(path.join(media, 'heic-still-64x48.hevc')));
const tiles = hevcStream(fs.readFileSync(path.join(media, 'heic-tiles-64x48.hevc')));

// One coded picture, primary item 1, with an Exif item (date taken, camera) describing it.
write('still.heic', heif({
    primary: 1,
    items: [
        { id: 1, type: 'hvc1', data: lengthPrefixed(still.pictures[0]), properties: [[0, true], [1, false]] },
        { id: 2, type: 'Exif', data: exifItem() },
    ],
    properties: [hvcC(still), ispe(64, 48)],
    references: [['cdsc', 2, [1]]],
}));

// A 2×2 grid of 64×48 tiles cropped to 120×90 (the grid's own size), turned a quarter anticlockwise by irot: shown
// 90×120. The grid's description lives in idat (construction method 1), the tiles in mdat.
write('grid-rotated.heic', heif({
    primary: 1,
    items: [
        { id: 1, type: 'grid', idat: gridData(2, 2, 120, 90), properties: [[2, false], [3, true]] },
        ...tiles.pictures.map((picture, i) => ({
            id: 2 + i, type: 'hvc1', hidden: true, data: lengthPrefixed(picture), properties: [[0, true], [1, false]],
        })),
    ],
    properties: [hvcC(tiles), ispe(64, 48), ispe(120, 90), irot(1)],
    references: [['dimg', 1, tiles.pictures.map((_, i) => 2 + i)]],
}));

/** The NAL units of an Annex B HEVC stream: parameter sets, and the slices of each picture. */
function hevcStream(bytes) {
    const units = [];
    let start = -1;
    for (let i = 0; i + 3 <= bytes.length; i++) {
        if (bytes[i] === 0 && bytes[i + 1] === 0 && bytes[i + 2] === 1) {
            if (start >= 0)
                units.push(trimZeros(bytes.subarray(start, i)));
            start = i + 3;
            i += 2;
        }
    }
    if (start >= 0)
        units.push(bytes.subarray(start));
    const stream = { vps: [], sps: [], pps: [], pictures: [] };
    for (const unit of units) {
        const type = (unit[0] >> 1) & 0x3f;
        // x265 repeats the parameter sets before each intra picture: the decoder configuration holds each once.
        if (type === 32) addOnce(stream.vps, unit);
        else if (type === 33) addOnce(stream.sps, unit);
        else if (type === 34) addOnce(stream.pps, unit);
        else if (type < 32) {
            // first_slice_segment_in_pic_flag, the first bit after the two-byte header, starts a picture.
            if (unit[2] & 0x80 || stream.pictures.length === 0)
                stream.pictures.push([]);
            stream.pictures.at(-1).push(unit);
        }
        // SEI, access unit delimiters: left out.
    }
    if (!stream.vps.length || !stream.sps.length || !stream.pps.length || !stream.pictures.length)
        throw new Error('not an HEVC stream with parameter sets and pictures');
    return stream;
}

function addOnce(units, unit) {
    if (!units.some(known => known.equals(unit)))
        units.push(unit);
}

/** A NAL unit before a start code may end with zero bytes of the next start code (00 00 00 01). */
function trimZeros(unit) {
    let end = unit.length;
    while (end > 0 && unit[end - 1] === 0)
        end--;
    return unit.subarray(0, end);
}

function lengthPrefixed(units) {
    return Buffer.concat(units.flatMap(unit => [u32(unit.length), unit]));
}

/** HEVCDecoderConfigurationRecord (ISO/IEC 14496-15 8.3.3): the profile from the SPS, 4:2:0 8-bit, 4-byte lengths. */
function hvcC(stream) {
    const sps = unescape(stream.sps[0]);
    // Two-byte NAL header, then vps id / max sub layers / nesting (1 byte), then the 12 bytes of the general
    // profile_tier_level: profile space, tier and profile; compatibility flags; constraint flags; level.
    const profile = sps.subarray(3, 15);
    const arrays = [[32, stream.vps], [33, stream.sps], [34, stream.pps]].map(([type, units]) => Buffer.concat([
        Buffer.from([0x80 | type]), u16(units.length), ...units.flatMap(unit => [u16(unit.length), unit]),
    ]));
    return box('hvcC', Buffer.concat([
        Buffer.from([1]), profile,
        Buffer.from([0xf0, 0x00, 0xfc, 0xfc | 1, 0xf8, 0xf8, 0, 0, 0x0f]), // chroma 4:2:0, 8 bits, 1 layer, nested, 4-byte lengths
        Buffer.from([arrays.length]), ...arrays,
    ]));
}

/** The RBSP of a NAL unit: the emulation prevention bytes (00 00 03) taken out. */
function unescape(unit) {
    const out = [];
    for (let i = 0; i < unit.length; i++) {
        if (i >= 2 && unit[i] === 3 && unit[i - 1] === 0 && unit[i - 2] === 0 && out.at(-1) === 0 && out.at(-2) === 0)
            continue;
        out.push(unit[i]);
    }
    return Buffer.from(out);
}

function ispe(width, height) {
    return fullBox('ispe', 0, 0, Buffer.concat([u32(width), u32(height)]));
}

/** ImageRotation: anticlockwise quarter turns. */
function irot(quarters) {
    return box('irot', Buffer.from([quarters & 3]));
}

/** ImageGrid (ISO/IEC 23008-12 6.6.2.3): version 0, 16-bit output size. */
function gridData(rows, columns, width, height) {
    return Buffer.concat([Buffer.from([0, 0, rows - 1, columns - 1]), u16(width), u16(height)]);
}

/** An Exif item: the offset of the TIFF header (0), then a little-endian TIFF block with IFD0 and the Exif IFD. */
function exifItem() {
    return Buffer.concat([u32(0), tiff([
        [0x010f, ASCII, 'SFE Phones'],
        [0x0110, ASCII, 'Pocket 3'],
    ], [[0x9003, ASCII, '2025:05:01 09:15:00']])]);
}

/**
 * A HEIF file: ftyp, meta (hdlr, pitm, iinf, iref, iprp, idat, iloc), mdat. `items` are { id, type, data | idat,
 * hidden, properties: [[index, essential]] }; `properties` the boxes of ipco (indexes from 0 here, 1-based in ipma).
 */
function heif({ primary, items, properties, references }) {
    const ftyp = box('ftyp', Buffer.concat([Buffer.from('heic'), u32(0), Buffer.from('mif1heic')]));
    const idat = Buffer.concat(items.filter(item => item.idat).map(item => item.idat));
    const iinf = fullBox('iinf', 0, 0, Buffer.concat([u16(items.length), ...items.map(item =>
        fullBox('infe', 2, item.hidden ? 1 : 0, Buffer.concat([u16(item.id), u16(0), Buffer.from(item.type), Buffer.from([0])])))]));
    const iref = fullBox('iref', 0, 0, Buffer.concat(references.map(([type, from, to]) =>
        box(type, Buffer.concat([u16(from), u16(to.length), ...to.map(u16)])))));
    const ipma = fullBox('ipma', 0, 0, Buffer.concat([u32(items.filter(item => item.properties).length),
        ...items.filter(item => item.properties).map(item => Buffer.concat([u16(item.id), Buffer.from([item.properties.length]),
            Buffer.from(item.properties.map(([index, essential]) => (essential ? 0x80 : 0) | (index + 1)))]))]));
    const iprp = box('iprp', Buffer.concat([box('ipco', Buffer.concat(properties)), ipma]));
    const parts = [
        fullBox('hdlr', 0, 0, Buffer.concat([u32(0), Buffer.from('pict'), Buffer.alloc(12), Buffer.from([0])])),
        fullBox('pitm', 0, 0, u16(primary)), iinf, iref, iprp, box('idat', idat),
    ];
    // iloc version 1 (construction methods), 4-byte offsets and lengths, no base offset: its size is known before
    // the offsets, so mdat's place is known.
    const ilocSize = 12 + 4 + items.length * (2 + 2 + 2 + 2 + 8);
    const metaSize = 12 + parts.reduce((sum, part) => sum + part.length, 0) + ilocSize;
    let mdatAt = ftyp.length + metaSize + 8;
    let idatAt = 0;
    const entries = items.map(item => {
        const method = item.idat ? 1 : 0;
        const length = (item.idat ?? item.data).length;
        const offset = item.idat ? idatAt : mdatAt;
        if (item.idat) idatAt += length; else mdatAt += length;
        return Buffer.concat([u16(item.id), u16(method), u16(0), u16(1), u32(offset), u32(length)]);
    });
    const iloc = fullBox('iloc', 1, 0, Buffer.concat([Buffer.from([0x44, 0x00]), u16(items.length), ...entries]));
    const meta = fullBox('meta', 0, 0, Buffer.concat([...parts, iloc]));
    if (meta.length !== metaSize)
        throw new Error(`meta box is ${meta.length} bytes, ${metaSize} expected`);
    const mdat = box('mdat', Buffer.concat(items.filter(item => !item.idat).map(item => item.data)));
    return Buffer.concat([ftyp, meta, mdat]);
}

// ---------- DNG ----------

// A DNG as cameras and converters write it: IFD0 a small uncompressed RGB thumbnail with the camera, the orientation
// (6: turned a quarter clockwise to be shown) and the Exif IFD; SubIFDs the raw sensor data (a 16×12 Bayer mosaic,
// 16-bit) and the full-size preview, a JPEG (compression 7) in one strip.
const preview = fs.readFileSync(path.join(media, 'testsrc-160x120.jpg'));
write('preview.dng', dng(preview));

// ---------- Pairs (picture-stacks.md) ----------

// A camera's RAW + JPEG, and a Live Photo: the same names before the extension, as cameras and iPhones write them.
write('IMG_0001.DNG', dng(preview));
write('IMG_0001.JPG', preview);
write('IMG_0002.HEIC', fs.readFileSync(path.join(output, 'still.heic')));
write('IMG_0002.MOV', fs.readFileSync(path.join(media, 'testsrc-1s-320x180.mp4')));

// ---------- Office documents (office-previews.md): make-office.mjs ----------

const png = fs.readFileSync(path.join(media, 'testsrc-64x48-still.png'));
for (const { name, entries } of officeSamples(preview, png))
    writeZip(path.join(output, name), entries);

// ---------- 3D models (model-viewer.md): make-models.mjs ----------

for (const { name, bytes } of modelSamples(png))
    write(name, bytes);
for (const { name, bytes } of designSamples(preview))
    write(name, bytes);

function dng(jpeg) {
    const thumbnail = Buffer.alloc(8 * 6 * 3, 0x80);
    const mosaic = Buffer.alloc(16 * 12 * 2);
    for (let i = 0; i < 16 * 12; i++)
        mosaic.writeUInt16LE((i * 337) % 4096, i * 2);
    const layout = tiffLayout();
    const ifd0 = layout.ifd();
    const raw = layout.ifd();
    const full = layout.ifd();
    const exif = layout.ifd();
    const thumbAt = layout.blob(thumbnail);
    const rawAt = layout.blob(mosaic);
    const jpegAt = layout.blob(jpeg);
    ifd0.entries = [
        [0x00fe, LONG, [1]], [0x0100, LONG, [8]], [0x0101, LONG, [6]], [0x0102, SHORT, [8, 8, 8]],
        [0x0103, SHORT, [1]], [0x0106, SHORT, [2]], [0x010f, ASCII, 'SFE Optics'], [0x0110, ASCII, 'Test R1'],
        [0x0111, LONG, [thumbAt]], [0x0112, SHORT, [6]], [0x0115, SHORT, [3]], [0x0116, LONG, [6]],
        [0x0117, LONG, [thumbnail.length]], [0x014a, LONG, [raw.at, full.at]], [0x8769, LONG, [exif.at]],
        [0xc612, BYTE, [1, 4, 0, 0]], [0xc614, ASCII, 'SFE Optics Test R1'],
    ];
    raw.entries = [
        [0x00fe, LONG, [0]], [0x0100, LONG, [16]], [0x0101, LONG, [12]], [0x0102, SHORT, [16]], [0x0103, SHORT, [1]],
        [0x0106, SHORT, [32803]], [0x0111, LONG, [rawAt]], [0x0115, SHORT, [1]], [0x0116, LONG, [12]],
        [0x0117, LONG, [mosaic.length]], [0x828d, SHORT, [2, 2]], [0x828e, BYTE, [0, 1, 1, 2]],
    ];
    full.entries = [
        [0x00fe, LONG, [1]], [0x0100, LONG, [160]], [0x0101, LONG, [120]], [0x0102, SHORT, [8, 8, 8]],
        [0x0103, SHORT, [7]], [0x0106, SHORT, [6]], [0x0111, LONG, [jpegAt]], [0x0115, SHORT, [3]],
        [0x0116, LONG, [120]], [0x0117, LONG, [jpeg.length]],
    ];
    exif.entries = [[0x9003, ASCII, '2025:06:02 18:45:30']];
    return layout.write();
}

/** A little-endian TIFF block with one IFD0 (and an Exif IFD when given). */
function tiff(ifd0Entries, exifEntries) {
    const layout = tiffLayout();
    const ifd0 = layout.ifd();
    const exif = layout.ifd();
    ifd0.entries = [...ifd0Entries, [0x8769, LONG, [exif.at]]];
    exif.entries = exifEntries;
    return layout.write();
}

/**
 * Lays IFDs out one after the other from offset 8, each followed by its values, then the blobs. `ifd().at` and
 * `blob()` are references resolved when written: an IFD's size depends only on its entries' types and counts, known
 * by then, so every offset is known before the entries are written.
 */
function tiffLayout() {
    const ifds = [];
    const blobs = [];
    const offsetOf = ifd => 8 + ifds.slice(0, ifds.indexOf(ifd)).reduce((sum, other) => sum + ifdSize(other.entries), 0);
    const blobOffset = index => 8 + ifds.reduce((sum, ifd) => sum + ifdSize(ifd.entries), 0)
        + blobs.slice(0, index).reduce((sum, blob) => sum + blob.length + (blob.length % 2), 0);
    return {
        ifd() {
            const ifd = { entries: [] };
            ifd.at = { valueOf: () => offsetOf(ifd) };
            ifds.push(ifd);
            return ifd;
        },
        blob(bytes) {
            const index = blobs.push(bytes) - 1;
            return { valueOf: () => blobOffset(index) };
        },
        write() {
            const parts = [Buffer.from([0x49, 0x49, 0x2a, 0, 8, 0, 0, 0])];
            for (const ifd of ifds)
                parts.push(writeIfd(ifd.entries, Number(ifd.at)));
            for (const blob of blobs)
                parts.push(blob, Buffer.alloc(blob.length % 2));
            return Buffer.concat(parts);
        },
    };
}

/**
 * Bytes an IFD takes with its values stored after it (each value padded to an even length), from the types and
 * counts only: the values may be offsets not known yet.
 */
function ifdSize(entries) {
    return 2 + entries.length * 12 + 4 + entries.reduce((sum, [, type, value]) => {
        const size = type === ASCII ? value.length + 1 : { [BYTE]: 1, [SHORT]: 2, [LONG]: 4 }[type] * value.length;
        return sum + (size > 4 ? size + (size % 2) : 0);
    }, 0);
}

function writeIfd(entries, at) {
    const sorted = [...entries].sort((a, b) => a[0] - b[0]);
    let dataAt = at + 2 + sorted.length * 12 + 4;
    const parts = [u16le(sorted.length)];
    const data = [];
    for (const entry of sorted) {
        const [tag, type, value] = entry;
        const bytes = valueBytes(entry);
        parts.push(u16le(tag), u16le(type), u32le(type === ASCII ? bytes.length : value.length));
        if (bytes.length <= 4) {
            parts.push(Buffer.concat([bytes, Buffer.alloc(4 - bytes.length)]));
        } else {
            parts.push(u32le(dataAt));
            const padded = bytes.length % 2 ? Buffer.concat([bytes, Buffer.alloc(1)]) : bytes;
            data.push(padded);
            dataAt += padded.length;
        }
    }
    parts.push(u32le(0));
    return Buffer.concat([...parts, ...data]);
}

function valueBytes([, type, value]) {
    if (type === ASCII)
        return Buffer.from(value + '\0', 'latin1');
    const unit = { [BYTE]: 1, [SHORT]: 2, [LONG]: 4 }[type];
    const bytes = Buffer.alloc(unit * value.length);
    value.forEach((item, i) => {
        const number = Number(item);
        if (type === BYTE) bytes.writeUInt8(number, i);
        else if (type === SHORT) bytes.writeUInt16LE(number, i * 2);
        else bytes.writeUInt32LE(number, i * 4);
    });
    return bytes;
}

// ---------- Helpers ----------

function write(name, bytes) {
    fs.writeFileSync(path.join(output, name), bytes);
}

function box(type, body) {
    return Buffer.concat([u32(body.length + 8), Buffer.from(type, 'latin1'), body]);
}

function fullBox(type, version, flags, body) {
    return box(type, Buffer.concat([u32((version << 24) | flags), body]));
}

function u16(value) { const b = Buffer.alloc(2); b.writeUInt16BE(value); return b; }
function u32(value) { const b = Buffer.alloc(4); b.writeUInt32BE(value >>> 0); return b; }
function u16le(value) { const b = Buffer.alloc(2); b.writeUInt16LE(value); return b; }
function u32le(value) { const b = Buffer.alloc(4); b.writeUInt32LE(value >>> 0); return b; }
