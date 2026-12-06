import { item } from '../../../testing/fakes';
import { findStacks, foldStacks, withStackParts } from './stack-rules';

const image = (path: string) => item(path, { kind: 'image' });
const video = (path: string, duration: number | null = 3) => item(path, { kind: 'video', duration });
const names = (items: readonly { name: string }[]) => items.map((file) => file.name);

describe('stack rules', () => {
    it('pairs a RAW file with its JPEG of the same name, whatever the case, the JPEG as cover', () => {
        const raw = image('Trip/IMG_1.CR2');
        const jpeg = image('Trip/img_1.JPG');
        const other = image('Trip/IMG_2.JPG');
        const stacks = findStacks([raw, jpeg, other]);

        const stack = stacks.get(raw.path)!;
        expect(stack.kind).toBe('raw');
        expect(stack.cover).toBe(jpeg);
        expect(names(stack.parts)).toEqual(['img_1.JPG', 'IMG_1.CR2']);
        expect(stacks.get(jpeg.path)).toBe(stack);
        expect(stacks.has(other.path)).toBe(false);
    });

    it('makes a Live Photo of a HEIC or JPEG and a short MOV, with every RAW of the same name', () => {
        const heic = image('IMG_7.HEIC');
        const mov = video('IMG_7.MOV');
        const dng = image('IMG_7.DNG');
        const stack = findStacks([heic, mov, dng]).get(mov.path)!;

        expect(stack.kind).toBe('live');
        expect(stack.cover).toBe(heic);
        expect(stack.motion).toBe(mov);
        expect(names(stack.parts)).toEqual(['IMG_7.HEIC', 'IMG_7.MOV', 'IMG_7.DNG']);
    });

    it('prefers the JPEG to the HEIC as cover', () => {
        const stack = findStacks([image('a.heic'), image('a.jpg'), image('a.nef')]).get('a.nef')!;
        expect(stack.cover.name).toBe('a.jpg');
    });

    it('leaves out a long video, another kind of file, files of other folders and files being written', () => {
        expect(findStacks([image('clip.jpg'), video('clip.mov', 60)]).size).toBe(0);
        expect(findStacks([image('a.jpg'), item('a.xmp'), item('a.txt')]).size).toBe(0);
        expect(findStacks([image('x/a.jpg'), image('y/a.cr2')]).size).toBe(0);
        expect(findStacks([image('a.jpg'), image('a.cr2.sfe-partial')]).size).toBe(0);
        expect(findStacks([image('a.png'), image('a.cr2')]).size).toBe(0);
    });

    it('takes a MOV of unknown length as a Live Photo', () => {
        expect(findStacks([image('a.jpg'), video('a.mov', null)]).get('a.mov')?.kind).toBe('live');
    });

    it('groups a burst named by its start time, the cover first, whatever the prefix of each picture', () => {
        const first = image('00001IMG_00001_BURST20190830165542445.jpg');
        const cover = image('00000IMG_00000_BURST20190830165542445_COVER.jpg');
        const other = image('00000IMG_00000_BURST20190830170000000_COVER.jpg');
        const stacks = findStacks([first, cover, other]);

        const stack = stacks.get(first.path)!;
        expect(stack.kind).toBe('burst');
        expect(stack.cover).toBe(cover);
        expect(names(stack.parts)).toEqual([cover.name, first.name]);
        expect(stacks.has(other.path)).toBe(false);
    });

    it('groups a numbered burst by its shared prefix, the first picture as cover when none is named so', () => {
        const one = image('IMG_20190101_120000_BURST001.jpg');
        const two = image('IMG_20190101_120000_BURST002.jpg');
        const apart = image('IMG_20190101_130000_BURST001.jpg');
        const stacks = findStacks([one, two, apart]);

        expect(stacks.get(two.path)?.cover).toBe(one);
        expect(stacks.has(apart.path)).toBe(false);
    });

    it('folds a stack where its first file is listed, so its tile stays put when the rest comes later', () => {
        const raw = image('IMG_1.CR2');
        const before = image('IMG_0.JPG');
        const jpeg = image('IMG_1.JPG');
        const after = image('IMG_2.JPG');
        const files = [before, raw, jpeg, after];

        expect(names(foldStacks(files, findStacks(files)))).toEqual(['IMG_0.JPG', 'IMG_1.JPG', 'IMG_2.JPG']);
        // The first page ended with the RAW file: it shows on its own until the JPEG comes.
        const firstPage = [before, raw];
        expect(names(foldStacks(firstPage, findStacks(firstPage)))).toEqual(['IMG_0.JPG', 'IMG_1.CR2']);
    });

    it('adds every file of the stacks to a list of items, each once', () => {
        const raw = image('IMG_1.CR2');
        const jpeg = image('IMG_1.JPG');
        const other = image('b.jpg');
        const stacks = findStacks([raw, jpeg, other]);

        expect(names(withStackParts([other, jpeg, raw], stacks))).toEqual(['b.jpg', 'IMG_1.JPG', 'IMG_1.CR2']);
    });
});
