# QR code to open SFE on a phone

Code: `Sfe.Api/Maintenance/LocalNetworkAddresses.cs`, route `GET api/system/addresses` (`SystemEndpoints`); client
`shared/qr/` (`phone-addresses.ts` the choice, `phone-link.component` the code or the reason, `qr-code.ts` the
drawing), `admin/phone-card/` (overview card), `library/phone-link/phone-link.dialog.ts` (⋮ menu entry), styles
`styles/phone-link.css` (the card shares `.exposure-check`'s rules). Tests: `NetworkAddressTests`, the specs next to
each file, `topbar.spec.ts`. User docs: `docs/administration/README.md#open-on-your-phone`, the ⋮ menu in
`docs/user-guide/signing-in.md`. Epic step QW4.1 (2026-12).

- **Encoder:** the `qrcode` package (MIT, 1.5.4) that the second step's setup already used, loaded with `import()`
  from `qr-code.ts` (level M, margin 2): no new dependency, out of the first download. `qr-code.spec.ts` checks the
  real package's symbol from ISO/IEC 18004 (finder and timing patterns, format bits: BCH remainder 0, level M).
- **Who sees what:** the overview card is shown to everyone who reaches the overview; it encodes the address the page
  was opened at (`document.baseURI`, so the virtual directory stays) when that isn't loopback. Only with
  `server.settings` does it ask the server for its addresses (opened at `localhost`); no new right.
- **The ⋮ entry** ("Open on your phone…", everyone, every mode) is client only: the page's own `location.href`
  (folder, search, file shown), never the server's addresses; at `localhost` it shows the reason. It lives in the
  listing dialogs' deferred chunk; the menu shows it once registered. ~1 kB raw added to the first download (the
  entry, the icon `qr`, the route's method, the CSS).
- **Server addresses** (`LocalNetworkAddresses.Describe`): from Kestrel's `IServerAddressesFeature`; a wildcard
  binding (`*`, `+`, `0.0.0.0`, `[::]`) gives this computer's IPv4 addresses on private networks (RFC 1918) of the
  interfaces that are up; a named host or IP is kept; loopback is left out. `thisComputerOnly` = at least one
  binding, all loopback (no binding known, as in the test server, is not "this computer only"). Inside a container
  (`DOTNET_RUNNING_IN_CONTAINER`) no interface address is given: they are the container's.
- **No code** (`PhoneBlock`): `local-mode` (a Local server refuses other computers, `RequestGuard`), checked first;
  `this-computer-only` (links to System › Installation, "Who can open SFE"); `not-found`; `loopback-page` (no
  server addresses known).
- **Screenshot** `admin-phone-code.png` (scene `phone`): the docs app is Local on localhost, so the scene rewrites
  `api/v1/config` (mode External) and answers `api/v1/system/addresses` through CDP's Fetch domain.
- The share dialog's link (`sharing/share-link.component.ts`) draws its QR code with the same `qrCodeImage`
  ([public-shares](public-shares.md)).
- While the name is announced on the local network, the server's addresses end with `http://<name>.local:<port>`
  ([local-name](local-name.md)).
