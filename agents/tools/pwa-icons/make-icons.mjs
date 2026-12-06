// Makes the installed app's icons (src/Sfe.Web/public/icons/*.png) from the logo (src/Sfe.Web/public/favicon.svg),
// drawn on a canvas in headless Edge (agents/tools/docs-screenshots/cdp.mjs). The PNGs are committed: run this again
// only after changing the logo or a size, then commit what it wrote.
// `node agents/tools/pwa-icons/make-icons.mjs [--out <folder>]`
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { launch } from '../docs-screenshots/cdp.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '../../..');
const args = process.argv.slice(2);
const outArg = args.indexOf('--out');
const out = outArg >= 0 ? path.resolve(args[outArg + 1]) : path.join(repo, 'src/Sfe.Web/public/icons');
const logo = fs.readFileSync(path.join(repo, 'src/Sfe.Web/public/favicon.svg'), 'utf8');

/** The dark theme's surface (styles/base/colors.css): behind the logo where a launcher wants a full square. */
const SURFACE = '#171a21';

// name, size, background (null: transparent), share of the square the logo's 24-unit box takes.
const ICONS = [
    ['icon-192.png', 192, null, 1],
    ['icon-512.png', 512, null, 1],
    // Maskable: launchers cut a circle or another shape out of it; the logo stays in the safe zone (80 %).
    ['maskable-192.png', 192, SURFACE, 0.7],
    ['maskable-512.png', 512, SURFACE, 0.7],
    // iOS fills transparent pixels with black and rounds the corners itself.
    ['apple-touch-icon.png', 180, SURFACE, 0.8],
];

function draw(size, background, share) {
    return `(async () => {
        const svg = ${JSON.stringify(logo)}.replace('<svg ', '<svg width="${size}" height="${size}" ');
        const image = new Image();
        image.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
        await image.decode();
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = ${size};
        const context = canvas.getContext('2d');
        ${background ? `context.fillStyle = '${background}'; context.fillRect(0, 0, ${size}, ${size});` : ''}
        const side = ${size} * ${share};
        const offset = (${size} - side) / 2;
        context.drawImage(image, offset, offset, side, side);
        return canvas.toDataURL('image/png');
    })()`;
}

const browser = await launch({ width: 600, height: 600 });
try {
    await browser.goto('about:blank', 300);
    fs.mkdirSync(out, { recursive: true });
    for (const [name, size, background, share] of ICONS) {
        const url = await browser.eval(draw(size, background, share));
        fs.writeFileSync(path.join(out, name), Buffer.from(url.split(',')[1], 'base64'));
        console.log(`  + ${name}`);
    }
} finally {
    await browser.close();
}
