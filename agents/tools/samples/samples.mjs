// Where the committed sample files are, and how to tell whether they still match what makes them
// (tests/samples/README.md). Shared by update-samples.mjs and the docs screenshots' run.mjs.
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
export const repo = path.resolve(here, '../../..');
export const samples = path.join(repo, 'tests/samples');
export const libraryFolder = path.join(samples, 'library');
export const mediaFolder = path.join(samples, 'media');
export const archivesFolder = path.join(samples, 'archives');
export const photosFolder = path.join(samples, 'photos');
export const formatsFolder = path.join(samples, 'formats');
export const manifestFile = path.join(samples, 'media.json');
export const lockFile = path.join(samples, 'samples.lock.json');

/** The scripts that make the sample library: a change to any of them means the library must be made again. */
export const libraryGenerators = ['make-media.mjs', 'make-epub.mjs', 'make-pdf.mjs', 'make-swf.mjs', 'make-zip.mjs']
    .map(name => path.join(repo, 'agents/tools/docs-screenshots', name));

/** The script that makes the tests' archives (7z by 7-Zip). */
export const archivesGenerator = path.join(repo, 'agents/tools/samples/make-archives.mjs');

/** The script that makes the photo details samples from two media of media.json. */
export const photosGenerator = path.join(repo, 'agents/tools/samples/make-photos.mjs');

/** The media make-photos.mjs starts from. */
export const photosInputs = ['testsrc-160x120.jpg', 'testsrc-1s-keys.mov'];

/** The script that makes the format samples (HEIC, DNG, pairs, office documents) from five media of media.json. */
export const formatsGenerator = path.join(repo, 'agents/tools/samples/make-formats.mjs');

/** The media make-formats.mjs starts from. */
export const formatsInputs = [
    'heic-still-64x48.hevc',
    'heic-tiles-64x48.hevc',
    'testsrc-160x120.jpg',
    'testsrc-1s-320x180.mp4',
    'testsrc-64x48-still.png',
];

/** Modules make-formats.mjs imports: a change to them makes the samples again too. */
const formatsModules = [
    path.join(repo, 'agents/tools/samples/make-office.mjs'),
    path.join(repo, 'agents/tools/samples/make-models.mjs'),
    path.join(repo, 'agents/tools/samples/make-design.mjs'),
    path.join(repo, 'agents/tools/docs-screenshots/make-zip.mjs'),
];

/** Video files differ at each encoding (libvpx, libx264 threads): kept as they are unless forced. */
export const unstableExtensions = new Set(['.webm', '.mp4', '.mkv', '.avi', '.mov']);

const sha = text => crypto.createHash('sha256').update(text).digest('hex').slice(0, 16);

/** A fingerprint of the library's generators, whatever the checkout's line endings. */
export function generatorHash() {
    return sha(libraryGenerators.map(file => fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n')).join('\0'));
}

/** A fingerprint of the archives' generator. */
export function archivesHash() {
    return sha(fs.readFileSync(archivesGenerator, 'utf8').replace(/\r\n/g, '\n'));
}

/** A fingerprint of the photo samples' generator and of its inputs (bytes: the video is kept unless forced). */
export function photosHash() {
    return generatedHash(photosGenerator, photosInputs);
}

/** A fingerprint of the format samples' generator and of its inputs. */
export function formatsHash() {
    const modules = formatsModules.map(file => fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n'));
    return sha([generatedHash(formatsGenerator, formatsInputs), ...modules].join('\0'));
}

function generatedHash(generator, inputNames) {
    const inputs = inputNames.map(name => {
        const file = path.join(mediaFolder, name);
        return fs.existsSync(file) ? sha(fs.readFileSync(file)) : 'missing';
    });
    return sha([fs.readFileSync(generator, 'utf8').replace(/\r\n/g, '\n'), ...inputs].join('\0'));
}

/** A fingerprint of how a test medium is made. */
export function argsHash(entry) {
    return sha(JSON.stringify(entry.args));
}

export function readManifest() {
    return JSON.parse(fs.readFileSync(manifestFile, 'utf8')).media;
}

export function readLock() {
    try {
        return JSON.parse(fs.readFileSync(lockFile, 'utf8'));
    } catch {
        return { library: {}, media: {} };
    }
}

/** The committed sample library matches its generators: it can be copied instead of made. */
export function libraryIsCurrent() {
    return fs.existsSync(libraryFolder) && readLock().library?.generator === generatorHash();
}

/** Every file under `root`, relative, with `/`. */
export function listFiles(root) {
    if (!fs.existsSync(root))
        return [];
    return fs.readdirSync(root, { recursive: true, withFileTypes: true })
        .filter(entry => entry.isFile())
        .map(entry => path.relative(root, path.join(entry.parentPath, entry.name)).split(path.sep).join('/'))
        .sort();
}
