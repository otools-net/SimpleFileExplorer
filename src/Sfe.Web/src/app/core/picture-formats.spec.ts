import { isConvertedPicture, isRawPicture } from './picture-formats';

describe('picture formats', () => {
    it('knows the HEIC and RAW pictures, whatever the case of their extension', () => {
        expect(isConvertedPicture({ name: 'IMG_0001.HEIC', kind: 'image' })).toBe(true);
        expect(isConvertedPicture({ name: 'a.heif', kind: 'image' })).toBe(true);
        expect(isConvertedPicture({ name: 'a.CR3', kind: 'image' })).toBe(true);
        expect(isConvertedPicture({ name: 'a.jpg', kind: 'image' })).toBe(false);
        expect(isConvertedPicture({ name: 'heic', kind: 'image' })).toBe(false);
    });

    it('marks only RAW files, and only when they are listed as pictures', () => {
        for (const name of ['a.cr2', 'a.cr3', 'a.nef', 'a.arw', 'a.dng', 'a.raf'])
            expect(isRawPicture({ name, kind: 'image' })).toBe(true);
        expect(isRawPicture({ name: 'a.heic', kind: 'image' })).toBe(false);
        expect(isRawPicture({ name: 'a.dng', kind: 'file' })).toBe(false);
    });
});
