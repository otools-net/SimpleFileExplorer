// The design file samples (design-files.md), written by make-formats.mjs into tests/samples/formats/: small but
// valid Photoshop, Illustrator, EPS and SVG files, each holding the picture SFE takes out of it. Written from the
// specifications (Adobe Photoshop File Formats Specification, Adobe EPSF 3.0 / TN 5002, PDF 1.7 with XMP, TIFF 6.0,
// SVG 1.1), not by any design program; byte-identical at each run for the same JPEG.
//
//   poster.psd        RGB 8-bit 64×48 composite (quadrants red, green, blue, white), PackBits rows, an alpha
//                     channel, the JPEG as its thumbnail resource and version info "has real composite"
//   gradient.psb      a large document (PSB): grayscale 16-bit 40×30, raw rows, no thumbnail
//   no-composite.psd  saved without "Maximize compatibility": version info says no real composite; the JPEG as its
//                     thumbnail (what SFE shows)
//   artwork.ai        a PDF-compatible Illustrator file: one page, its XMP holding the JPEG as xmpGImg:image
//   logo.eps          a DOS EPS binary header: PostScript and a 64×48 RGB TIFF preview (the quadrants)
//   photo.eps         a text EPS with Photoshop's %BeginPhotoshop hex comments: the JPEG as thumbnail resource
//   drawing.svg       a 200×100 drawing, with what SFE removes before drawing it: a script, an onload handler, a
//                     picture from another file, a use of another file, a style sheet importing an address

/** The samples, as `{ name, bytes }`, around `jpeg` (the thumbnails and previews: JPEG bytes, 160×120). */
export function designSamples(jpeg) {
    return [
        { name: 'poster.psd', bytes: poster(jpeg) },
        { name: 'gradient.psb', bytes: gradient() },
        { name: 'no-composite.psd', bytes: noComposite(jpeg) },
        { name: 'artwork.ai', bytes: artwork(jpeg) },
        { name: 'logo.eps', bytes: logoEps() },
        { name: 'photo.eps', bytes: photoEps(jpeg) },
        { name: 'drawing.svg', bytes: Buffer.from(drawingSvg(), 'utf8') },
    ];
}

/** An RGB 8-bit Photoshop document of `width` × `height`, `colour(x, y)` giving [r, g, b]; PackBits rows. */
export function rgbPhotoshop(width, height, colour) {
    const planes = [0, 1, 2].map(c => plane(width, height, (x, y) => colour(x, y)[c]));
    return psd({
        version: 1, channels: 3, width, height, depth: 8, mode: RGB, resources: [versionInfo(true)],
        image: packBitsImage(planes, height, false),
    });
}

/** An Illustrator file (PDF with XMP) whose thumbnail is `jpeg`. */
export const illustratorWithThumbnail = jpeg => artwork(jpeg);

/** A text EPS whose Photoshop comments hold `jpeg` as thumbnail. */
export const epsWithThumbnail = jpeg => photoEps(jpeg);

const RGB = 3, GRAYSCALE = 1;
const RED = [255, 0, 0], GREEN = [0, 255, 0], BLUE = [0, 0, 255], WHITE = [255, 255, 255];

/** The colour at (x, y) of a picture in four quadrants: red, green over blue, white. */
function quadrant(x, y, width, height) {
    const right = x >= width / 2, bottom = y >= height / 2;
    return bottom ? (right ? WHITE : BLUE) : (right ? GREEN : RED);
}

// ---------- Photoshop ----------

function poster(jpeg) {
    const [width, height] = [64, 48];
    const planes = [0, 1, 2].map(c => plane(width, height, (x, y) => quadrant(x, y, width, height)[c]));
    planes.push(plane(width, height, () => 255)); // alpha
    return psd({
        version: 1, channels: 4, width, height, depth: 8, mode: RGB,
        resources: [versionInfo(true), thumbnailResource(jpeg)],
        image: packBitsImage(planes, height, false),
    });
}

function gradient() {
    const [width, height] = [40, 30];
    // 16-bit big-endian samples: a ramp from black on the left to white on the right.
    const row = Buffer.alloc(width * 2);
    for (let x = 0; x < width; x++)
        row.writeUInt16BE(Math.round(x * 65535 / (width - 1)), x * 2);
    const image = Buffer.concat([u16(0), ...Array.from({ length: height }, () => row)]);
    return psd({ version: 2, channels: 1, width, height, depth: 16, mode: GRAYSCALE, resources: [], image });
}

function noComposite(jpeg) {
    const [width, height] = [64, 48];
    // Photoshop writes a white composite then: its version info says it isn't the picture.
    const planes = [0, 1, 2].map(() => plane(width, height, () => 255));
    return psd({
        version: 1, channels: 3, width, height, depth: 8, mode: RGB,
        resources: [versionInfo(false), thumbnailResource(jpeg)],
        image: packBitsImage(planes, height, false),
    });
}

/** One channel's rows (8-bit), each a Buffer. */
function plane(width, height, sample) {
    return Array.from({ length: height }, (_, y) => Buffer.from(Array.from({ length: width }, (_, x) => sample(x, y))));
}

/** Header, empty color mode data, the image resources, an empty layer section, the image data. */
function psd({ version, channels, width, height, depth, mode, resources, image }) {
    const header = Buffer.concat([Buffer.from('8BPS'), u16(version), Buffer.alloc(6), u16(channels), u32(height),
        u32(width), u16(depth), u16(mode)]);
    const blocks = Buffer.concat(resources);
    const layers = version === 2 ? Buffer.alloc(8) : u32(0);
    return Buffer.concat([header, u32(0), u32(blocks.length), blocks, layers, image]);
}

/** An image resource block: 8BIM, id, empty name (padded to 2 bytes), size, data padded to even. */
function resource(id, data) {
    return Buffer.concat([Buffer.from('8BIM'), u16(id), Buffer.alloc(2), u32(data.length), data,
        Buffer.alloc(data.length % 2)]);
}

/** 1057 version info: version 1, has real merged data, writer and reader names (empty Unicode), file version 1. */
function versionInfo(real) {
    return resource(1057, Buffer.concat([u32(1), Buffer.from([real ? 1 : 0]), u32(0), u32(0), u32(1)]));
}

/** 1036 thumbnail: format 1 (JPEG), 160×120, row bytes, sizes, 24 bits, 1 plane, then the JFIF data. */
function thumbnailResource(jpeg) {
    const [width, height] = [160, 120];
    const rowBytes = Math.ceil(width * 24 / 32) * 4;
    return resource(1036, Buffer.concat([u32(1), u32(width), u32(height), u32(rowBytes), u32(rowBytes * height),
        u32(jpeg.length), u16(24), u16(1), jpeg]));
}

/** Compression 1: every row's byte count (2 bytes, 4 in a PSB), then the PackBits rows, channel after channel. */
function packBitsImage(planes, height, large) {
    const rows = planes.flat().map(packBits);
    const counts = rows.map(row => (large ? u32 : u16)(row.length));
    return Buffer.concat([u16(1), ...counts, ...rows]);
}

/** PackBits: runs of 2 or more equal bytes as (1 − n, byte), the rest as literals (n − 1, bytes). */
function packBits(row) {
    const out = [];
    let at = 0;
    while (at < row.length) {
        let run = 1;
        while (at + run < row.length && run < 128 && row[at + run] === row[at])
            run++;
        if (run >= 2) {
            out.push((257 - run) & 0xff, row[at]);
            at += run;
            continue;
        }
        let end = at + 1;
        while (end < row.length && end - at < 128 && !(end + 1 < row.length && row[end] === row[end + 1]))
            end++;
        out.push(end - at - 1, ...row.subarray(at, end));
        at = end;
    }
    return Buffer.from(out);
}

// ---------- Illustrator (PDF with XMP) ----------

function artwork(jpeg) {
    const base64 = jpeg.toString('base64').match(/.{1,76}/g).join('&#xA;');
    const xmp = '<?xpacket begin="﻿" id="W5M0MpCehiHzreSzNTczkc9d"?>\n'
        + '<x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">'
        + '<rdf:Description rdf:about="" xmlns:xmp="http://ns.adobe.com/xap/1.0/" '
        + 'xmlns:xmpGImg="http://ns.adobe.com/xap/1.0/g/img/"><xmp:CreatorTool>SFE samples</xmp:CreatorTool>'
        + '<xmp:Thumbnails><rdf:Alt><rdf:li rdf:parseType="Resource"><xmpGImg:width>160</xmpGImg:width>'
        + '<xmpGImg:height>120</xmpGImg:height><xmpGImg:format>JPEG</xmpGImg:format>'
        + `<xmpGImg:image>${base64}</xmpGImg:image></rdf:li></rdf:Alt></xmp:Thumbnails>`
        + '</rdf:Description></rdf:RDF></x:xmpmeta>\n<?xpacket end="w"?>';
    const content = '1 0 0 RG 4 w 10 10 180 100 re S';
    return pdf([
        '<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>',
        '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
        '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 120] /Contents 5 0 R >>',
        stream('<< /Type /Metadata /Subtype /XML', Buffer.from(xmp, 'utf8')),
        stream('<<', Buffer.from(content, 'latin1')),
    ]);
}

function stream(dictionary, bytes) {
    return Buffer.concat([Buffer.from(`${dictionary} /Length ${bytes.length} >>\nstream\n`, 'latin1'), bytes,
        Buffer.from('\nendstream', 'latin1')]);
}

/** A PDF file of these objects (numbered from 1), with its cross-reference table. */
function pdf(objects) {
    const parts = [Buffer.from('%PDF-1.6\n%\xE2\xE3\xCF\xD3\n', 'latin1')];
    const offsets = [];
    let length = parts[0].length;
    objects.forEach((object, i) => {
        const bytes = Buffer.concat([Buffer.from(`${i + 1} 0 obj\n`, 'latin1'),
            Buffer.isBuffer(object) ? object : Buffer.from(object, 'latin1'), Buffer.from('\nendobj\n', 'latin1')]);
        offsets.push(length);
        parts.push(bytes);
        length += bytes.length;
    });
    const xref = [`xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`,
        ...offsets.map(offset => `${String(offset).padStart(10, '0')} 00000 n \n`),
        `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${length}\n%%EOF\n`].join('');
    return Buffer.concat([...parts, Buffer.from(xref, 'latin1')]);
}

// ---------- EPS ----------

const POSTSCRIPT = ['%!PS-Adobe-3.0 EPSF-3.0', '%%BoundingBox: 0 0 64 48', '%%Creator: SFE samples',
    '%%EndComments', '1 0 0 setrgbcolor 0 24 32 24 rectfill', 'showpage', '%%EOF', ''].join('\n');

/** The DOS EPS binary header (30 bytes), the PostScript, then the TIFF preview; no WMF. */
function logoEps() {
    const ps = Buffer.from(POSTSCRIPT, 'latin1');
    const tiff = rgbTiff(64, 48, (x, y) => quadrant(x, y, 64, 48));
    const header = Buffer.alloc(30);
    header.set([0xC5, 0xD0, 0xD3, 0xC6]);
    header.writeUInt32LE(30, 4);
    header.writeUInt32LE(ps.length, 8);
    header.writeUInt32LE(30 + ps.length, 20);
    header.writeUInt32LE(tiff.length, 24);
    header.writeUInt16LE(0xFFFF, 28);
    return Buffer.concat([header, ps, tiff]);
}

/** A text EPS as Photoshop writes one: its image resources as hex comment lines after %BeginPhotoshop. */
function photoEps(jpeg) {
    const resources = thumbnailResource(jpeg);
    const hex = resources.toString('hex').toUpperCase().match(/.{1,64}/g).map(line => `% ${line}`);
    const lines = POSTSCRIPT.split('\n');
    const end = lines.indexOf('%%EndComments') + 1;
    return Buffer.from([...lines.slice(0, end), `%BeginPhotoshop: ${resources.length}`, ...hex, '%EndPhotoshop',
        ...lines.slice(end)].join('\n'), 'latin1');
}

/** An uncompressed little-endian RGB TIFF: one strip. */
function rgbTiff(width, height, colour) {
    const pixels = Buffer.alloc(width * height * 3);
    for (let y = 0; y < height; y++)
        for (let x = 0; x < width; x++)
            pixels.set(colour(x, y), (y * width + x) * 3);
    const SHORT = 3, LONG = 4;
    const entries = 10;
    const ifdAt = 8, bitsAt = ifdAt + 2 + entries * 12 + 4, dataAt = bitsAt + 6;
    const ifd = [[256, SHORT, width], [257, SHORT, height], [258, SHORT, 3, bitsAt], [259, SHORT, 1],
        [262, SHORT, 2], [273, LONG, dataAt], [277, SHORT, 3], [278, SHORT, height], [279, LONG, pixels.length],
        [284, SHORT, 1]];
    const out = Buffer.alloc(dataAt + pixels.length);
    out.set([0x49, 0x49, 0x2A, 0, ifdAt, 0, 0, 0]);
    out.writeUInt16LE(entries, ifdAt);
    ifd.forEach(([tag, type, count, value], i) => {
        const at = ifdAt + 2 + i * 12;
        out.writeUInt16LE(tag, at);
        out.writeUInt16LE(type, at + 2);
        out.writeUInt32LE(value === undefined ? 1 : count, at + 4);
        const data = value === undefined ? count : value;
        if (type === SHORT && value === undefined)
            out.writeUInt16LE(data, at + 8);
        else
            out.writeUInt32LE(data, at + 8);
    });
    [8, 8, 8].forEach((bits, i) => out.writeUInt16LE(bits, bitsAt + i * 2));
    out.set(pixels, dataAt);
    return out;
}

// ---------- SVG ----------

function drawingSvg() {
    return `<?xml version="1.0" encoding="UTF-8"?>
<?xml-stylesheet href="http://example.invalid/sheet.css"?>
<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="200" height="100"
     viewBox="0 0 200 100" onload="alert(1)">
  <style>@import url("http://example.invalid/import.css"); .sea { fill: #0000ff; }</style>
  <style>.sun { fill: #ff0000; }</style>
  <script>document.title = 'ran';</script>
  <rect class="sea" x="0" y="50" width="200" height="50"/>
  <circle class="sun" cx="50" cy="25" r="20"/>
  <image href="file:///etc/passwd" x="0" y="0" width="10" height="10"/>
  <image xlink:href="secret.png" x="0" y="0" width="10" height="10"/>
  <use href="other.svg#shape"/>
  <rect x="150" y="10" width="40" height="30" fill="url(http://example.invalid/paint.svg#p)"/>
  <foreignObject width="100" height="100"><div xmlns="http://www.w3.org/1999/xhtml">hello</div></foreignObject>
</svg>
`;
}

function u16(value) {
    const bytes = Buffer.alloc(2);
    bytes.writeUInt16BE(value);
    return bytes;
}

function u32(value) {
    const bytes = Buffer.alloc(4);
    bytes.writeUInt32BE(value);
    return bytes;
}
