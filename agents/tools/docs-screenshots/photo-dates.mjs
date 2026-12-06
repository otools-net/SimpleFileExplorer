// Dates taken for the sample library's photos, for the timeline and On this day screenshots (shots.mjs `timeline`,
// `dashboard`): an EXIF block holding DateTimeOriginal (EXIF 2.32 / CIPA DC-008, TIFF 6.0: a little-endian TIFF with
// IFD0 pointing to an Exif IFD) is put after the JPEG's start marker. The library is the run's own copy; each file
// keeps its modification time, so the other shots' listings show what they did.
import fs from 'node:fs';
import path from 'node:path';

/** A photo of the sample library and when it was "taken" (`yyyy:MM:dd HH:mm:ss`, the camera's clock). */
function datesFor(today) {
    const day = `${String(today.getMonth() + 1).padStart(2, '0')}:${String(today.getDate()).padStart(2, '0')}`;
    return [
        ['2025 Mountains/Summit.jpg', '2025:09:14 11:20:00'],
        ['2025 Mountains/Valley at noon.jpg', '2025:09:14 12:05:00'],
        ['2025 Mountains/Forest trail.jpg', '2025:09:13 09:40:00'],
        ['2025 Mountains/Autumn lake.jpg', '2025:09:12 17:10:00'],
        ['2025 Mountains/Blue hour.jpg', '2025:09:12 19:55:00'],
        ['2025 Mountains/Starry sky.jpg', '2025:09:11 23:30:00'],
        ['2024 Beach trip/Sunset over the bay.jpg', '2024:07:21 21:15:00'],
        ['2024 Beach trip/Night swim.jpg', '2024:07:20 22:40:00'],
        ['2024 Beach trip/Lighthouse.jpg', '2024:07:20 16:00:00'],
        ['2024 Beach trip/Harbour.jpg', '2024:07:19 10:30:00'],
        ['2024 Beach trip/Dunes.jpg', '2024:07:18 15:45:00'],
        ['2024 Beach trip/Morning waves.jpg', '2024:07:18 08:10:00'],
        ['Family/Winter walk.jpg', '2024:01:28 14:00:00'],
        ['Family/Garden party.jpg', '2023:06:03 16:30:00'],
        ['Family/Birthday evening.jpg', '2023:03:11 19:00:00'],
        // Today's month and day in earlier years: the dashboard's On this day card.
        ['Sunrise.jpg', `2022:${day} 06:45:00`],
        ['Family/Picnic.jpg', `2019:${day} 13:15:00`],
    ];
}

/** Gives the photos of `library`'s Photos folder their dates taken; files that have one already are left. */
export function datePhotos(library, today = new Date()) {
    for (const [file, taken] of datesFor(today)) {
        const full = path.join(library, 'Photos', file);
        // The seed deletes one (Autumn lake.jpg, a deleted tagged file).
        if (!fs.existsSync(full)) continue;
        const jpeg = fs.readFileSync(full);
        if (jpeg.includes(Buffer.from('Exif\0\0'))) continue;
        const { atime, mtime } = fs.statSync(full);
        fs.writeFileSync(full, Buffer.concat([jpeg.subarray(0, 2), exifSegment(taken), jpeg.subarray(2)]));
        fs.utimesSync(full, atime, mtime);
    }
}

/** An APP1 segment: "Exif\0\0" and a TIFF whose IFD0 points to an Exif IFD with DateTimeOriginal. */
function exifSegment(taken) {
    const date = Buffer.from(`${taken}\0`, 'ascii'); // 20 bytes
    const tiff = Buffer.alloc(8 + 18 + 18 + date.length);
    tiff.write('II', 0, 'ascii');
    tiff.writeUInt16LE(42, 2);
    tiff.writeUInt32LE(8, 4); // IFD0
    entries(tiff, 8, [[0x8769, 4, 1, 26]]); // ExifIFDPointer (LONG) -> the Exif IFD at 26
    entries(tiff, 26, [[0x9003, 2, date.length, 44]]); // DateTimeOriginal (ASCII) -> its text at 44
    date.copy(tiff, 44);
    const body = Buffer.concat([Buffer.from('Exif\0\0', 'ascii'), tiff]);
    const head = Buffer.alloc(4);
    head.writeUInt16BE(0xffe1, 0);
    head.writeUInt16BE(body.length + 2, 2);
    return Buffer.concat([head, body]);
}

/** An IFD at `offset` with its entries (tag, type, count, value or offset) and no next IFD. */
function entries(tiff, offset, list) {
    tiff.writeUInt16LE(list.length, offset);
    list.forEach(([tag, type, count, value], i) => {
        const at = offset + 2 + i * 12;
        tiff.writeUInt16LE(tag, at);
        tiff.writeUInt16LE(type, at + 2);
        tiff.writeUInt32LE(count, at + 4);
        tiff.writeUInt32LE(value, at + 8);
    });
    tiff.writeUInt32LE(0, offset + 2 + list.length * 12);
}
