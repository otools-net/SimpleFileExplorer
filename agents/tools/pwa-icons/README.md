# Icons of the installed app

`make-icons.mjs` draws the icons of the installed app (PWA: [pwa](../../docs/features/pwa.md)) from the logo,
`src/Sfe.Web/public/favicon.svg`, on a canvas in headless Edge (`../docs-screenshots/cdp.mjs`; no npm packages), into
`src/Sfe.Web/public/icons/`. The PNGs are committed; two runs on one Edge write the same bytes.

```sh
node agents/tools/pwa-icons/make-icons.mjs            # writes src/Sfe.Web/public/icons/*.png
node agents/tools/pwa-icons/make-icons.mjs --out <dir> # elsewhere (to compare)
```

| File | Size | What |
|---|---|---|
| `icon-192.png`, `icon-512.png` | 192, 512 | the logo on transparent (`purpose: any`) |
| `maskable-192.png`, `maskable-512.png` | 192, 512 | on the dark surface, the logo in the safe zone (`purpose: maskable`) |
| `apple-touch-icon.png` | 180 | on the dark surface (iOS fills transparency with black) |

Run it again after changing the logo or a size, and keep `manifest.webmanifest` and `index.html` in step.
