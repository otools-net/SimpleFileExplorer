import { accentShades, contrast, parseColor } from './accent-shades';

describe('Accent shades', () => {
    // The same colours as the server's AccentShadesTests: the preview and the style sheet must agree.
    const CASES: [string, string, string, boolean, string, string, boolean][] = [
        ['#f5b544', '#f5b544', '#000000', false, '#ba8a34', '#000000', true],
        ['#1a237e', '#5a61a2', '#ffffff', true, '#1a237e', '#ffffff', false],
        ['#2f6fe0', '#2f6fe0', '#ffffff', false, '#2f6fe0', '#ffffff', false],
        ['#ffff00', '#ffff00', '#000000', false, '#999900', '#000000', true],
        ['#000000', '#666666', '#ffffff', true, '#000000', '#ffffff', false],
        ['#ffffff', '#ffffff', '#000000', false, '#949494', '#000000', true],
    ];

    it.each(CASES)(
        'gives %s a shade that stands out on each theme',
        (chosen, dark, darkText, darkAdjusted, light, lightText, lightAdjusted) => {
            const shades = accentShades(chosen)!;

            expect(shades.chosen).toBe(chosen);
            expect([shades.dark.color, shades.dark.textColor, shades.dark.adjusted]).toEqual([
                dark,
                darkText,
                darkAdjusted,
            ]);
            expect([shades.light.color, shades.light.textColor, shades.light.adjusted]).toEqual([
                light,
                lightText,
                lightAdjusted,
            ]);
            expect(shades.dark.ratio).toBeGreaterThanOrEqual(3);
            expect(shades.light.ratio).toBeGreaterThanOrEqual(3);
        },
    );

    it('reads only colours written with # and hexadecimal digits', () => {
        expect(accentShades('#ABC')!.chosen).toBe('#aabbcc');
        expect(accentShades(' #2F6FE0 ')!.chosen).toBe('#2f6fe0');
        for (const text of [null, '', 'red', '2f6fe0', '#2f6fe', '#12345g', '#2f6fe0;}'])
            expect(accentShades(text)).toBeNull();
    });

    it("measures WCAG's contrast ratio", () => {
        expect(contrast([0, 0, 0], [255, 255, 255])).toBeCloseTo(21, 9);
        expect(contrast(parseColor('#777777')!, [255, 255, 255])).toBeCloseTo(4.48, 2);
    });
});
