// Makes the backend tests' archives that need another program (tests/samples/README.md): 7z, encrypted zips (AES,
// ZipCrypto), and zips compressed with Deflate64, BZip2, LZMA, PPMd and XZ, by 7-Zip. Plain zips and tars are written by the tests themselves (.NET writes them).
// Also the comic books (comic.cbz, comic.cb7) of the comic reader's tests; a CBR comes from SharpCompress' Rar5.rar
// (tests/samples/third-party), nothing free writes RAR.
//
//   node agents/tools/samples/make-archives.mjs <output folder> <7z program>
//
// The content is a small tree of text files with fixed times, so that the plain archives come out the same at each
// run; the encrypted ones differ (a random salt), as videos do.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import zlib from 'node:zlib';

const [output, sevenZip] = process.argv.slice(2);
if (!output || !sevenZip)
    throw new Error('usage: make-archives.mjs <output folder> <7z program>');

/** The tree inside every archive: what ArchiveReaderTests expects to find. */
const tree = {
    'readme.txt': 'An archive made for the tests.\n',
    'Photos/2024/día uno.txt': 'Unicode names survive.\n',
    'Photos/2024/notes.txt': 'x'.repeat(4096) + '\n',
    'Deep/a/b/c/d/e/bottom.txt': 'Five folders down.\n',
};
const fixedTime = new Date('2024-05-06T07:08:10Z');

const content = fs.mkdtempSync(path.join(os.tmpdir(), 'sfe-archives-'));
try {
    for (const [name, text] of Object.entries(tree)) {
        const file = path.join(content, ...name.split('/'));
        fs.mkdirSync(path.dirname(file), { recursive: true });
        fs.writeFileSync(file, text);
    }
    // Folders after files: writing a file changes its folder's time.
    for (const entry of fs.readdirSync(content, { recursive: true, withFileTypes: true }).reverse())
        fs.utimesSync(path.join(entry.parentPath, entry.name), fixedTime, fixedTime);

    fs.mkdirSync(output, { recursive: true });
    const make = (name, type, ...switches) => {
        const target = path.resolve(output, name);
        fs.rmSync(target, { force: true });
        // -mtc=off -mta=off: only modified times (the same at each run); "*" from inside the folder: relative names.
        execFileSync(sevenZip, ['a', '-bd', '-bso0', `-t${type}`, '-mtc=off', '-mta=off', ...switches, target, '*'], { cwd: content, stdio: 'inherit' });
    };
    make('tree-solid.7z', '7z', '-mx=5', '-ms=on');
    make('tree-files-encrypted.7z', '7z', '-mx=5', '-psecret');
    make('tree-names-encrypted.7z', '7z', '-mx=5', '-psecret', '-mhe=on');
    // Zips with a password: their names stay in clear, the data is encrypted.
    make('tree-aes256.zip', 'zip', '-mx=5', '-psecret', '-mem=AES256');
    make('tree-aes128.zip', 'zip', '-mx=5', '-psecret', '-mem=AES128');
    make('tree-zipcrypto.zip', 'zip', '-mx=5', '-psecret', '-mem=ZipCrypto');
    // Zips with the other methods (Windows writes Deflate64 for files over 2 GB): plain, the same at each run.
    make('tree-deflate64.zip', 'zip', '-mx=5', '-mm=Deflate64');
    make('tree-bzip2.zip', 'zip', '-mx=5', '-mm=BZip2');
    make('tree-lzma.zip', 'zip', '-mx=5', '-mm=LZMA');
    make('tree-ppmd.zip', 'zip', '-mx=5', '-mm=PPMd');
    make('tree-xz.zip', 'zip', '-mx=5', '-mm=XZ');
    makeComics(output);
} finally {
    fs.rmSync(content, { recursive: true, force: true });
}

/**
 * Comic books (comic-reader.md): plain-coloured PNG pages in chapter folders, named so that only a natural order reads
 * them right (Chapter 2 before Chapter 10, Page 2 before Page 10), and a ComicInfo.xml that is no page. The cover
 * (Chapter 1/Page 1) is the only page of 60×90; a spread (Chapter 2/Page 1) is twice as wide as the others.
 */
function makeComics(folder) {
    const pages = {
        'ComicInfo.xml': '<?xml version="1.0"?>\n<ComicInfo><Title>Test comic</Title></ComicInfo>\n',
        'Chapter 1/Page 1.png': png(60, 90, [200, 40, 40]),
        'Chapter 1/Page 2.png': png(50, 75, [40, 160, 40]),
        'Chapter 1/Page 10.png': png(50, 75, [40, 40, 200]),
        'Chapter 2/Page 1.png': png(100, 75, [200, 160, 40]),
        'Chapter 10/Page 1.png': png(50, 75, [120, 40, 160]),
    };
    const comic = fs.mkdtempSync(path.join(os.tmpdir(), 'sfe-comic-'));
    try {
        for (const [name, data] of Object.entries(pages)) {
            const file = path.join(comic, ...name.split('/'));
            fs.mkdirSync(path.dirname(file), { recursive: true });
            fs.writeFileSync(file, data);
        }
        for (const entry of fs.readdirSync(comic, { recursive: true, withFileTypes: true }).reverse())
            fs.utimesSync(path.join(entry.parentPath, entry.name), fixedTime, fixedTime);
        for (const [name, type] of [['comic.cbz', 'zip'], ['comic.cb7', '7z']]) {
            const target = path.resolve(folder, name);
            fs.rmSync(target, { force: true });
            execFileSync(sevenZip, ['a', '-bd', '-bso0', `-t${type}`, '-mx=5', '-mtc=off', '-mta=off', target, '*'], { cwd: comic, stdio: 'inherit' });
        }
    } finally {
        fs.rmSync(comic, { recursive: true, force: true });
    }
}

/** A PNG of one colour (8-bit RGB, no filter): small, and the same bytes at each run. */
function png(width, height, [r, g, b]) {
    const row = Buffer.concat([Buffer.from([0]), Buffer.from(Array.from({ length: width }, () => [r, g, b]).flat())]);
    const chunk = (type, data) => {
        const length = Buffer.alloc(4);
        length.writeUInt32BE(data.length);
        const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
        const crc = Buffer.alloc(4);
        crc.writeUInt32BE(zlib.crc32(body));
        return Buffer.concat([length, body, crc]);
    };
    const header = Buffer.alloc(13);
    header.writeUInt32BE(width, 0);
    header.writeUInt32BE(height, 4);
    header.set([8, 2, 0, 0, 0], 8);
    return Buffer.concat([
        Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
        chunk('IHDR', header),
        chunk('IDAT', zlib.deflateSync(Buffer.concat(Array.from({ length: height }, () => row)))),
        chunk('IEND', Buffer.alloc(0)),
    ]);
}
