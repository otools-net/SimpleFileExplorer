# Branding: server name, logo, accent colour, sign-in picture

Code: server `Sfe.Core/Branding/` (`AccentShades`, `RgbColor`, `BrandingImages`, `BrandingImageCheck`),
`Options/Browsing/BrandingOptions.cs`, `Settings/Models/BrandingSettings.cs`,
`Sfe.Api/Endpoints/AppSettings/Branding*` (`BrandingEndpoints`, `BrandingStyleSheet`, `BrandingSources`); client
`core/branding/` (`Branding` service, `BrandMarkComponent`, `BrandedTitle`), `admin/branding/` (setup panel,
`accent-shades.ts`), `settings/tabs/branding-settings.ts`, `styles/branding.css` (lazy, the panel's `styleUrl`),
`index.html` (the style sheet's link). Tests: `Sfe.Tests/Branding/`,
`AnonymousRouteTests`; specs in `core/branding/`, `admin/branding/`. User docs:
[interface › Branding](../../../docs/administration/interface.md#branding) (`admin-interface-branding.png`,
`login-branding.png`: scene `branding`). Epic step E10.1 (2026-12-07). No migration.

## Where things live

- **Name and colour** are server settings `branding.name` / `branding.accent` (`Sfe:Branding:Name`, `Accent`):
  `SettingCatalog` makes the `branding.` prefix server-level, right `server.settings`; saved with `PATCH api/settings`
  like any setting. Validation: name ≤ 40 characters, no control characters; accent `#rgb`/`#rrggbb` (normalised to
  lower-case `#rrggbb`).
- **Pictures** are files beside `settings.json`: `<settings dir>/branding/{logo|background}.{png|jpg|webp}`, one per
  kind (saving one format deletes the others). Not a library's work folder: branding is the server's, and the work
  folder is per space. The backup takes them (`config/branding/…`, `BackupSources`).
- Routes (`ApiRoutes.Branding`): `GET branding` (view), `GET|PUT|DELETE branding/logo` and `branding/background`;
  plus `GET /branding.css` outside the API (`MapBrandingStyleSheet`, not in OpenAPI). GETs are anonymous (pinned in
  `AnonymousRouteTests`); PUT/DELETE need `server.settings`.

## Accent before first paint (decision)

- `index.html` links `branding.css` (a normal `<link rel=stylesheet>`): the colour is there on the first paint,
  including the first visit of a browser and the sign-in page. Chosen over a value cached by `theme-boot.ts` (flash on
  a first visit, and after each change) and over an inline `<style>` (the CSP has `style-src 'self'` for sheets;
  nothing is injected into `index.html`, which `MapStaticAssets` serves as a file).
- **Outside `/api` on purpose**: the share page must call only `api/v1/shared/*` (`share.spec.ts`,
  `share-drop.spec.ts` check it), `RequestGuard` never sees the path (no 503 before the setup or during an update,
  which would be a stylesheet MIME error and an e2e "server: 503"), and the worker treats it as a top-level sheet
  (network first, kept for offline starts). `ng serve` proxies it (`proxy.conf.json`).
- The sheet's rules are `:root:root { --accent; --accent-contrast }` and `:root:root[data-theme='light'] {…}`: one
  step more specific than `colors.css`, so they win whatever the order of the sheets. Without an accent: a comment.
- `Cache-Control: no-cache` + ETag (hash of the text): one 304 per page load.
- **Branding reads under the API are never refused** by `RequestGuard` (`ApiRoutes.IsBrandingRead`: GET/HEAD under
  `branding`), nor given a space by `TenantMiddleware`: the sign-in page of a Local server seen from another computer,
  the update page. The share page doesn't load the view (`App`: not on `guestPage`).
- After a save, the admin panel calls `Branding.refresh()`, which re-reads the view and loads the sheet again under
  `?v=<now>`, replacing the old `<link>` once the new one loaded (no fallback flash).

## Contrast

- `AccentShades.Of` (C#) and `admin/branding/accent-shades.ts` (TS, the live preview) compute the same thing: keep
  them in step; both test files hold the same six colours.
- Per theme: the chosen colour if its WCAG contrast with the theme's `--surface` (dark `#171a21`, light `#ffffff`) is
  ≥ 3:1, else the first of 50 steps (2 % each) towards white (dark theme) or black (light theme) that reaches it.
  Rounding of channels: half away from zero in both. Text on the accent: black or white, whichever contrasts more
  (always ≥ 4.58:1).
- Adjust, don't refuse: a brand colour fits both themes only within a narrow band of luminance; the panel says
  "too dark / too light … SFE uses the shade #…". SFE's own light accent `#c9860f` is itself just over 3:1 on white.
- `--folder` and `--mark-bg` keep SFE's amber (folders stay yellow).

## Security

- Uploads are untrusted bytes: PNG (signature + `IHDR`), JPEG (`FF D8 FF`) or WebP (`RIFF…WEBP`) by magic bytes only,
  never the name or the sent `Content-Type`; size read by `MediaDimensions.ReadImageHeader`; limits logo 1 MB and
  2048² pixels, background 10 MB and 40 M pixels, no side over 16384. Not re-encoded (no image library on the server).
- **SVG is refused** (markup sniffed for the message): it would need `SvgCleaner` and a script-free serving path for
  little gain.
- Served from SFE's route with the type of its format, `nosniff` (global), `Content-Security-Policy:
  SecurityHeaders.FilePolicy` (sandbox) and `Cross-Origin-Resource-Policy` as every answer. `?v=<ticks-length>` links:
  `immutable` when the version matches, `no-cache` otherwise.
- The name is text everywhere (Angular interpolation, `translate="no"`); the CSS has only colours that were parsed and
  written back. The client uses a picture link only if it matches `^api/v1/branding/(logo|background)\?v=[0-9a-f-]+$`
  (`pictureLink`), so the login page's `background-image: url("…")` binding can't carry anything else.
- The PUT body is read up to the limit + 1 (`RequestSizeLimitAttribute` too): a bigger body is refused (413 by Kestrel
  or 400 by the check).

## Client

- `Branding` (root): `load()` once from `App`, the view kept in `localStorage` `sfe.branding` so the next load shows
  the name and logo at once; `Api` taken lazily from the injector (specs without HttpClient still render brand marks).
- `sfe-brand-mark` (`display: contents`) inside every `.brand` (top bars of the listing, dashboard, activity, health,
  received, admin, migration; login, setup, password change): the logo `<img>` or the folder icon, and the name
  (24ch, ellipsis). Phones hide `.brand` in the listing as before.
- `BrandedTitle` replaces `Title` (app.config.ts): a title ending with ` – SFE` gets ` – <name>`; written again when
  the name arrives (effect). The pages keep calling `setTitle('… – SFE')`.
- Login page host: `with-background` class and `background-image` from `Branding.background()`.
- Not done: the PWA manifest's name (static `manifest.webmanifest`; serving it from the server would change its URL,
  which an installed app's identity may hang on). The installed app keeps "SFE".
