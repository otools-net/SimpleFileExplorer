# SheetJS Community Edition (vendored)

SFE reads spreadsheets in the viewer with SheetJS CE (agents/docs/features/office-previews.md). Its releases are
published only on SheetJS's own server, as a tarball npm fetches by its address; npm installs that refuse remote
tarballs (`allow-remote=none`) can't take it. So the release tarball itself is kept here, unchanged, and
`package.json` names it by a local path (`"xlsx": "file:vendor/sheetjs/xlsx-0.20.3.tgz"`): `npm ci` installs it
offline like any package (into `node_modules/xlsx`, so the build lists its licence in `3rdpartylicenses.txt`).

- Version: **0.20.3**, from `https://cdn.sheetjs.com/xlsx-0.20.3/xlsx-0.20.3.tgz`, downloaded 2026-12-07.
- SHA-256 of the tarball: `8dc73fc3b00203e72d176e85b50938627c7b086e607c682e8d3c22c02bb99fe8` (`package-lock.json`
  holds its SHA-512 as `integrity`).
- Licence: Apache-2.0. `LICENSE` here is the tarball's `package/LICENSE`, copied so it can be read without unpacking.
  The module SFE bundles (`xlsx.mjs`) is all SheetJS's own code (its ssf, cfb and crc32 included): no third-party code.
- `.gitattributes` keeps this folder byte for byte (`-text`), so the hashes hold on every checkout.

## Updating it

1. Find the latest version in `https://cdn.sheetjs.com/xlsx.lst`; read its changes and the security advisories
   (`https://cdn.sheetjs.com/advisories`).
2. Download `https://cdn.sheetjs.com/xlsx-<version>/xlsx-<version>.tgz` into an empty temp folder, note its SHA-256,
   unpack it there (`tar -xzf`), check that `package/LICENSE` is still Apache-2.0 and that `package/xlsx.mjs` bundles
   no code under another licence.
3. Put the new tarball here in place of the old one, copy its `package/LICENSE` over `LICENSE`, and update the
   version, address, date and hash above.
4. In `src/Sfe.Web`: `npm install xlsx@file:vendor/sheetjs/xlsx-<version>.tgz` (updates `package.json` and
   `package-lock.json`), then the spreadsheet tests (`node agents/tools/tests/run.mjs web -- --include=
   src/app/formats/office/spreadsheet-sheets.spec.ts`), `npm run build` (the `xlsx` chunk and
   `3rdpartylicenses.txt`) and `ApiTests.WebClientHasNoExternalResources`.
