import { TestBed } from '@angular/core/testing';
import { readTileSize, TILE_SIZES, TileSize } from './tile-size';

describe('tile size', () => {
    afterEach(() => {
        localStorage.removeItem('sfe.tileSize');
        document.documentElement.style.removeProperty('--tile-scale');
    });

    it('reads the size this browser keeps, back within the slider', () => {
        expect(readTileSize()).toBe(TILE_SIZES.usual);
        localStorage.setItem('sfe.tileSize', '150');
        expect(readTileSize()).toBe(150);
        localStorage.setItem('sfe.tileSize', '900');
        expect(readTileSize()).toBe(TILE_SIZES.max);
        localStorage.setItem('sfe.tileSize', 'large');
        expect(readTileSize()).toBe(TILE_SIZES.usual);
    });

    it('keeps a new size and sets it on the page as a factor', () => {
        const tiles = TestBed.inject(TileSize);
        tiles.set(140);
        TestBed.tick();

        expect(localStorage.getItem('sfe.tileSize')).toBe('140');
        expect(tiles.scale()).toBe(1.4);
        expect(document.documentElement.style.getPropertyValue('--tile-scale')).toBe('1.4');
        tiles.set(10);
        expect(tiles.size()).toBe(TILE_SIZES.min);
    });
});
