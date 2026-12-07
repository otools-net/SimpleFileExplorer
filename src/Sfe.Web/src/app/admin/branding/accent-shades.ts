import type { AccentShade, AccentShades } from '../../core/branding/branding.models';

/**
 * Each theme's shade of an accent colour, for the preview of Administration › Interface › Branding: the server
 * computes the same for the style sheet (`AccentShades`, Sfe.Core/Branding): keep the two in step. The colour itself
 * when it stands out from the theme's surface by 3:1 (WCAG 2, parts of the interface), else the first shade 2 %, 4 %…
 * of the way to white (dark theme) or black (light theme) that does.
 */

type Rgb = readonly [number, number, number];

/** The contrast an accent needs with the theme's surface. */
export const MINIMUM_CONTRAST = 3;
const DARK_SURFACE: Rgb = [0x17, 0x1a, 0x21];
const WHITE: Rgb = [255, 255, 255];
const BLACK: Rgb = [0, 0, 0];
const STEPS = 50;

/** The shades of `accent` (`#rrggbb` or `#rgb`); null when it isn't a colour. */
export function accentShades(accent: string | null | undefined): AccentShades | null {
    const color = parseColor(accent);
    return color
        ? { chosen: hex(color), dark: shadeOn(color, DARK_SURFACE, WHITE), light: shadeOn(color, WHITE, BLACK) }
        : null;
}

/** `#rrggbb` or `#rgb`, any case, as its three channels; null for anything else. */
export function parseColor(text: string | null | undefined): Rgb | null {
    const match = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(text?.trim() ?? '');
    if (!match) return null;
    const digits = match[1].length === 3 ? [...match[1]].map((digit) => digit + digit).join('') : match[1];
    return [0, 2, 4].map((at) => parseInt(digits.slice(at, at + 2), 16)) as unknown as Rgb;
}

/** WCAG 2's contrast ratio of two colours, from 1 to 21. */
export function contrast(a: Rgb, b: Rgb): number {
    const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x);
    return (light + 0.05) / (dark + 0.05);
}

export function hex(color: Rgb): string {
    return '#' + color.map((channel) => channel.toString(16).padStart(2, '0')).join('');
}

function shadeOn(color: Rgb, surface: Rgb, away: Rgb): AccentShade {
    let shade = color;
    for (let step = 1; contrast(shade, surface) < MINIMUM_CONTRAST && step <= STEPS; step++)
        shade = towards(color, away, step / STEPS);
    const text = contrast(shade, BLACK) >= contrast(shade, WHITE) ? BLACK : WHITE;
    return {
        color: hex(shade),
        textColor: hex(text),
        ratio: Math.round(contrast(shade, surface) * 100) / 100,
        adjusted: hex(shade) !== hex(color),
    };
}

function towards(color: Rgb, other: Rgb, amount: number): Rgb {
    // Halves rounded away from zero, as the server's MidpointRounding.AwayFromZero (all values here are positive).
    return color.map((channel, i) => Math.floor(channel + (other[i] - channel) * amount + 0.5)) as unknown as Rgb;
}

function luminance(color: Rgb): number {
    const [r, g, b] = color.map((channel) => {
        const value = channel / 255;
        return value <= 0.04045 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4);
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
