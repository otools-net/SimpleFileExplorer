// Makes the photo details samples (tests/samples/photos/): pictures and a video carrying EXIF, GPS, XMP, IPTC and
// QuickTime metadata with known values, for PhotoDetailsReaderTests. Written from the specifications (EXIF 2.32 /
// CIPA DC-008, TIFF 6.0, XMP ISO 16684-1, IPTC-IIM 4.2, QuickTime File Format), not by any other program, so that
// every value is known and the files come out byte-identical at each run.
//
//   node agents/tools/samples/make-photos.mjs <output folder> <media folder>
//
// Inputs (made by ffmpeg from tests/samples/media.json): testsrc-160x120.jpg, a plain JPEG the metadata blocks are put
// into, and testsrc-1s-keys.mov, whose QuickTime keys ffmpeg writes in moov/udta/meta, moved here to moov/meta where
// Apple's cameras write them. update-samples.mjs runs this when it or its inputs change (fingerprint in the lock file).
import fs from 'node:fs';
import path from 'node:path';

const [output, media] = process.argv.slice(2);
if (!output || !media)
    throw new Error('usage: make-photos.mjs <output folder> <media folder>');
fs.mkdirSync(output, { recursive: true });

const ASCII = 2, SHORT = 3, LONG = 4, RATIONAL = 5, BYTE = 1;

const jpeg = fs.readFileSync(path.join(media, 'testsrc-160x120.jpg'));

// A Fujifilm-like picture taken in Lisbon, in summer time (+01:00), with a title, keywords and 4 stars in XMP.
write('exif-gps-xmp.jpg', withSegments(jpeg, [
    exifSegment(false, {
        ifd0: [
            [0x010f, ASCII, 'SFE Optics'],                     // Make
            [0x0110, ASCII, 'Test X100'],                      // Model
            [0x0112, SHORT, [1]],                              // Orientation
        ],
        exif: [
            [0x829a, RATIONAL, [[1, 250]]],                    // ExposureTime 1/250
            [0x829d, RATIONAL, [[28, 10]]],                    // FNumber 2.8
            [0x8827, SHORT, [3200]],                           // ISO
            [0x9003, ASCII, '2024:07:14 10:30:15'],            // DateTimeOriginal
            [0x9004, ASCII, '2024:07:14 10:30:16'],            // DateTimeDigitized
            [0x9011, ASCII, '+01:00'],                         // OffsetTimeOriginal
            [0x920a, RATIONAL, [[35, 1]]],                     // FocalLength 35 mm
            [0xa434, ASCII, 'SFE 35mm F2'],                    // LensModel
        ],
        gps: [
            [0x0000, BYTE, [2, 3, 0, 0]],                      // GPSVersionID
            [0x0001, ASCII, 'N'],                              // 38° 42' 50.4" N
            [0x0002, RATIONAL, [[38, 1], [42, 1], [504, 10]]],
            [0x0003, ASCII, 'W'],                              // 9° 8' 21.6" W
            [0x0004, RATIONAL, [[9, 1], [8, 1], [216, 10]]],
        ],
    }),
    xmpSegment(`<rdf:Description rdf:about=""
    xmlns:dc="http://purl.org/dc/elements/1.1/"
    xmlns:xmp="http://ns.adobe.com/xap/1.0/"
    xmp:Rating="4">
   <dc:title><rdf:Alt><rdf:li xml:lang="x-default">Tram in Lisbon</rdf:li></rdf:Alt></dc:title>
   <dc:subject><rdf:Bag><rdf:li>tram</rdf:li><rdf:li>Lisbon</rdf:li><rdf:li>summer</rdf:li></rdf:Bag></dc:subject>
  </rdf:Description>`),
]));

// A local time without offset (big-endian TIFF), a Windows rating of 2 and IPTC's title, keywords and another date
// (EXIF's date wins).
write('exif-local-iptc.jpg', withSegments(jpeg, [
    exifSegment(true, {
        ifd0: [
            [0x010f, ASCII, 'SFE Phones'],
            [0x0110, ASCII, 'Pocket 2'],
            [0x4746, SHORT, [2]],                              // Rating (Windows)
        ],
        exif: [
            [0x9003, ASCII, '2023:01:02 14:05:09'],
        ],
    }),
    photoshopSegment([
        [0, Buffer.from([0, 4])],                              // record version
        [5, 'Harbour at dusk'],                                // ObjectName
        [25, 'harbour'],                                       // Keywords
        [25, 'boats'],
        [55, '20230102'],                                      // DateCreated
        [60, '153000+0100'],                                   // TimeCreated
    ]),
]));

// A QuickTime movie with Apple's keys: date with offset, make, model, place.
write('quicktime-keys.mov', moveKeysToMoov(fs.readFileSync(path.join(media, 'testsrc-1s-keys.mov'))));

function write(name, bytes) {
    fs.writeFileSync(path.join(output, name), bytes);
}

/** The JPEG with these segments put right after its start-of-image marker. */
function withSegments(source, segments) {
    if (source[0] !== 0xff || source[1] !== 0xd8)
        throw new Error('not a JPEG');
    return Buffer.concat([source.subarray(0, 2), ...segments, source.subarray(2)]);
}

function segment(marker, body) {
    const head = Buffer.alloc(4);
    head.writeUInt16BE(0xff00 | marker, 0);
    head.writeUInt16BE(body.length + 2, 2);
    return Buffer.concat([head, body]);
}

/** APP1 "Exif": a TIFF block with IFD0, the Exif IFD and the GPS IFD (pointers 0x8769 and 0x8825). */
function exifSegment(bigEndian, { ifd0, exif = [], gps = [] }) {
    const writer = tiffWriter(bigEndian);
    // Laid out in order: IFD0, Exif IFD, GPS IFD; the pointers are known once the sizes are.
    const pointers = [];
    if (exif.length)
        pointers.push([0x8769, LONG, [0]]);
    if (gps.length)
        pointers.push([0x8825, LONG, [0]]);
    const first = [...ifd0, ...pointers];
    const exifAt = 8 + ifdSize(first);
    const gpsAt = exifAt + (exif.length ? ifdSize(exif) : 0);
    for (const pointer of pointers)
        pointer[2] = [pointer[0] === 0x8769 ? exifAt : gpsAt];
    const blocks = [writer.ifd(first, 8)];
    if (exif.length)
        blocks.push(writer.ifd(exif, exifAt));
    if (gps.length)
        blocks.push(writer.ifd(gps, gpsAt));
    const header = Buffer.from(bigEndian ? [0x4d, 0x4d, 0, 0x2a, 0, 0, 0, 8] : [0x49, 0x49, 0x2a, 0, 8, 0, 0, 0]);
    return segment(0xe1, Buffer.concat([Buffer.from('Exif\0\0', 'latin1'), header, ...blocks]));
}

/** Bytes an IFD takes with its values stored after it (each value padded to an even length). */
function ifdSize(entries) {
    return 2 + entries.length * 12 + 4 + entries.reduce((sum, entry) => {
        const size = valueBytes(entry).length;
        return sum + (size > 4 ? size + (size % 2) : 0);
    }, 0);
}

function valueBytes([, type, value], bigEndian = false) {
    if (type === ASCII)
        return Buffer.from(value + '\0', 'latin1');
    const unit = { [BYTE]: 1, [SHORT]: 2, [LONG]: 4, [RATIONAL]: 8 }[type];
    const bytes = Buffer.alloc(unit * value.length);
    value.forEach((item, i) => {
        if (type === BYTE)
            bytes.writeUInt8(item, i);
        else if (type === SHORT)
            bigEndian ? bytes.writeUInt16BE(item, i * 2) : bytes.writeUInt16LE(item, i * 2);
        else if (type === LONG)
            bigEndian ? bytes.writeUInt32BE(item, i * 4) : bytes.writeUInt32LE(item, i * 4);
        else
            item.forEach((part, j) => bigEndian ? bytes.writeUInt32BE(part, i * 8 + j * 4) : bytes.writeUInt32LE(part, i * 8 + j * 4));
    });
    return bytes;
}

function tiffWriter(bigEndian) {
    const u16 = (value) => { const b = Buffer.alloc(2); bigEndian ? b.writeUInt16BE(value) : b.writeUInt16LE(value); return b; };
    const u32 = (value) => { const b = Buffer.alloc(4); bigEndian ? b.writeUInt32BE(value) : b.writeUInt32LE(value); return b; };
    return {
        /** One IFD at offset `at` of the TIFF block, its values after it; no next IFD. */
        ifd(entries, at) {
            const sorted = [...entries].sort((a, b) => a[0] - b[0]);
            let dataAt = at + 2 + sorted.length * 12 + 4;
            const parts = [u16(sorted.length)];
            const data = [];
            for (const entry of sorted) {
                const [tag, type, value] = entry;
                const bytes = valueBytes(entry, bigEndian);
                const count = type === ASCII ? bytes.length : value.length;
                parts.push(u16(tag), u16(type), u32(count));
                if (bytes.length <= 4) {
                    parts.push(Buffer.concat([bytes, Buffer.alloc(4 - bytes.length)]));
                } else {
                    parts.push(u32(dataAt));
                    const padded = bytes.length % 2 ? Buffer.concat([bytes, Buffer.alloc(1)]) : bytes;
                    data.push(padded);
                    dataAt += padded.length;
                }
            }
            parts.push(u32(0));
            return Buffer.concat([...parts, ...data]);
        },
    };
}

/** APP1 with an XMP packet holding one rdf:Description. */
function xmpSegment(description) {
    const packet = `<?xpacket begin="\u{feff}" id="W5M0MpCehiHzreSzNTczkc9d"?>
<x:xmpmeta xmlns:x="adobe:ns:meta/">
 <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">
  ${description}
 </rdf:RDF>
</x:xmpmeta>
<?xpacket end="r"?>`;
    return segment(0xe1, Buffer.concat([Buffer.from('http://ns.adobe.com/xap/1.0/\0', 'latin1'), Buffer.from(packet, 'utf8')]));
}

/** APP13 "Photoshop 3.0" with one 8BIM resource 0x0404 holding IPTC-IIM record 2 datasets. */
function photoshopSegment(datasets) {
    const iptc = Buffer.concat(datasets.map(([number, value]) => {
        const data = typeof value === 'string' ? Buffer.from(value, 'utf8') : value;
        const head = Buffer.from([0x1c, 2, number, 0, 0]);
        head.writeUInt16BE(data.length, 3);
        return Buffer.concat([head, data]);
    }));
    const size = Buffer.alloc(4);
    size.writeUInt32BE(iptc.length);
    const resource = Buffer.concat([
        Buffer.from('8BIM', 'latin1'), Buffer.from([0x04, 0x04]), Buffer.from([0, 0]), size, iptc,
        Buffer.alloc(iptc.length % 2),
    ]);
    return segment(0xed, Buffer.concat([Buffer.from('Photoshop 3.0\0', 'latin1'), resource]));
}

/**
 * The movie with its moov/udta/meta box moved to moov/meta, as a QuickTime meta box (no version and flags). The
 * movie data must come before moov: moov shrinks by 4 bytes, which would move frames placed after it.
 */
function moveKeysToMoov(movie) {
    const top = boxes(movie, 0, movie.length);
    const moov = top.find(box => box.type === 'moov');
    const mdat = top.find(box => box.type === 'mdat');
    if (!moov || !mdat || mdat.start > moov.start)
        throw new Error('testsrc-1s-keys.mov: expected mdat before moov');
    const children = boxes(movie, moov.start + 8, moov.end);
    const udta = children.find(box => box.type === 'udta');
    const meta = udta && boxes(movie, udta.start + 8, udta.end).find(box => box.type === 'meta');
    if (!meta)
        throw new Error('testsrc-1s-keys.mov: no moov/udta/meta (ffmpeg -movflags use_metadata_tags)');
    // QuickTime's meta box has no version and flags: the 4 bytes after its header are dropped.
    const keys = Buffer.concat([box('meta', movie.subarray(meta.start + 12, meta.end))]);
    const udtaRest = Buffer.concat([movie.subarray(udta.start + 8, meta.start), movie.subarray(meta.end, udta.end)]);
    const inner = children.flatMap(child => child === udta
        ? (udtaRest.length ? [box('udta', udtaRest)] : [])
        : [movie.subarray(child.start, child.end)]);
    return Buffer.concat([
        movie.subarray(0, moov.start),
        box('moov', Buffer.concat([...inner, keys])),
        movie.subarray(moov.end),
    ]);
}

function boxes(bytes, start, end) {
    const found = [];
    for (let at = start; at + 8 <= end;) {
        const size = bytes.readUInt32BE(at);
        if (size < 8)
            throw new Error(`unexpected box size ${size} at ${at}`);
        found.push({ type: bytes.toString('latin1', at + 4, at + 8), start: at, end: at + size });
        at += size;
    }
    return found;
}

function box(type, body) {
    const head = Buffer.alloc(8);
    head.writeUInt32BE(body.length + 8);
    head.write(type, 4, 'latin1');
    return Buffer.concat([head, body]);
}
