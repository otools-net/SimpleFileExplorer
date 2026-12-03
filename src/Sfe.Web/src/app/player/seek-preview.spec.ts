import { TrickplayManifest } from '../core/models/task.models';
import { frameTile } from './seek-preview';

const info: TrickplayManifest = {
    interval: 10,
    count: 25,
    columns: 4,
    rows: 3,
    tileWidth: 320,
    tileHeight: 180,
    sheets: 3,
    version: 1,
};

describe('seek preview', () => {
    it('finds the frame of a moment in its sheet, at most 240 pixels wide', () => {
        expect(frameTile(info, 0, 1200)).toEqual({
            sheet: 0,
            width: 240,
            height: 135,
            size: '960px 405px',
            position: '0px 0px',
        });
        // Frame 14: the second sheet, its third cell (column 2, row 0).
        expect(frameTile(info, 142, 1200)).toEqual(expect.objectContaining({ sheet: 1, position: '-480px 0px' }));
    });

    it('keeps the last frame for the end, and a third of a narrow player', () => {
        expect(frameTile(info, 10_000, 300)).toEqual({
            sheet: 2,
            width: 100,
            height: 56,
            size: '400px 168px',
            position: '0px 0px',
        });
    });
});
