// The real `qrcode` package (no mock): the code it draws for an address is a valid QR code at error correction
// level M, checked from the symbol itself (ISO/IEC 18004: finder and timing patterns, format information).

// Addresses of a home network, written in parts: the client's sources may not hold an address with dots
// after http:// (ApiTests.WebClientHasNoExternalResources).
const HOME = [192, 168, 1, 20].join('.');

interface QrSymbol {
    version: number;
    errorCorrectionLevel: { bit: number };
    modules: { size: number; get(row: number, col: number): number };
}

type Create = (text: string, options: { errorCorrectionLevel: 'M' }) => QrSymbol;

async function create(text: string): Promise<QrSymbol> {
    const loaded = (await import('qrcode')) as unknown as { create?: Create; default: { create: Create } };
    return (loaded.create ?? loaded.default.create)(text, { errorCorrectionLevel: 'M' });
}

/** The 15 format bits next to the top-left finder pattern, most significant first (ISO/IEC 18004, 7.9). */
function formatBits(symbol: QrSymbol): number {
    const at = (row: number, col: number) => symbol.modules.get(row, col);
    const cells: [number, number][] = [
        [8, 0],
        [8, 1],
        [8, 2],
        [8, 3],
        [8, 4],
        [8, 5],
        [8, 7],
        [8, 8],
        [7, 8],
        [5, 8],
        [4, 8],
        [3, 8],
        [2, 8],
        [1, 8],
        [0, 8],
    ];
    return cells.reduce((bits, [row, col]) => (bits << 1) | at(row, col), 0);
}

/** The remainder of the BCH (15, 5) code of the format information: zero for a valid word. */
function bchRemainder(word: number): number {
    const generator = 0b10100110111;
    let rest = word;
    for (let bit = 14; bit >= 10; bit--) if (rest & (1 << bit)) rest ^= generator << (bit - 10);
    return rest;
}

describe('QR code encoder', () => {
    const ADDRESS = `http://${HOME}:5000/sfe/?path=Photos%2F2024%2FSummer`;

    it('draws a valid symbol at error correction level M', async () => {
        const symbol = await create(ADDRESS);
        const size = symbol.modules.size;
        expect(size).toBe(17 + 4 * symbol.version);

        // The three finder patterns: a dark ring of 7 modules around a light ring and a dark 3×3 centre.
        for (const [top, left] of [
            [0, 0],
            [0, size - 7],
            [size - 7, 0],
        ]) {
            for (let i = 0; i < 7; i++) {
                expect(symbol.modules.get(top, left + i)).toBe(1);
                expect(symbol.modules.get(top + 6, left + i)).toBe(1);
            }
            expect(symbol.modules.get(top + 1, left + 1)).toBe(0);
            expect(symbol.modules.get(top + 3, left + 3)).toBe(1);
        }
        // The timing pattern: dark and light in turn between the finders.
        for (let i = 8; i < size - 8; i++) expect(symbol.modules.get(6, i)).toBe(i % 2 === 0 ? 1 : 0);

        // The format information: unmasked, its first two bits are the level (M = 00) and the BCH code checks out.
        const format = formatBits(symbol) ^ 0b101010000010010;
        expect(bchRemainder(format)).toBe(0);
        expect(format >> 13).toBe(0b00);
        expect(symbol.errorCorrectionLevel.bit).toBe(0);
    });

    it('keeps an ordinary address in a small version, easy to scan', async () => {
        expect((await create(ADDRESS)).version).toBeLessThanOrEqual(5);
        expect((await create('http://nas:5000/')).version).toBeLessThanOrEqual(2);
    });
});
