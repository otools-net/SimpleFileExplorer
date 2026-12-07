# Exposure check

Code: `Sfe.Api/Security/ExposureChecks/ExposureCheck.cs` (`ExposureItem`, `ExposureLevel`), `UnannouncedProxy.cs`
(`ProxySighting`), `ExposureNotes.cs` (the middleware), `LocalVisitor` (`ComesUnforwarded`, `PageOfAnotherHost`), route
`GET api/system/exposure` (`SystemEndpoints`), the getting-started item (`GettingStartedEndpoints`); client
`admin/exposure/` (card, `exposure-texts.ts`), placed by `getting-started.component.html`, `styles/exposure-check.css`;
"Use https only" on the installation page ([installation-page](installation-page.md)). Tests: `ExposureCheckTests`,
`UnannouncedProxyTests`, `exposure-check.component.spec.ts`. User docs: `docs/administration/README.md#exposure-check`.
Why: audit 2026-12 B1, B2 ([security-audit-2026-12](../development/security-audit-2026-12.md)).

- **What it knows:** the configuration, read when asked (`AllowedHosts`, `LinksOutsideLibrary`, guests per space,
  the Windows service's account, ffmpeg's source year), and what requests showed since the start: https seen, plain
  http from a public address (`OutboundPolicy.IsPublic`), an unannounced proxy. Each of those is a flag set once
  (`Interlocked`), so a request costs a few reads ([scale](../development/scale.md)); nothing per visitor, nothing
  stored: a restart forgets them.
- **`ExposureNotes`** runs right after `UseForwardedHeaders` on every request (not only `/api`): a proxy that says
  who it serves is resolved by then (the visitor's address, `X-Original-For` left), so only a silent one is
  noticed.
- **Unannounced proxy** (`UnannouncedProxy`): a loopback connection without forwarding headers whose `Origin` /
  `Referer` names an http(s) page on a host that isn't loopback, and whose `Sec-Fetch-Site` is absent or
  `same-origin` (another site's page in the owner's browser is not a proxy). One security warning per start naming
  the page and the proxy lines (nginx, Apache). Checked live: `agents/tools/proxy-check/`.
- **Modes:** a Local server reports only the unannounced proxy (such a proxy opens it to the internet); the rest is
  about External servers. The card shows on a Local server only when something was found, on an External one
  always ("Nothing found" when all is well).
- **Levels:** `warning` (to fix: unannounced proxy, http from the internet, https not required) and `notice` (fine at
  home: any host, guests, links followed, Local System, ffmpeg's source two years old or more). The getting-started
  item `exposure` (External, `server.settings`) is done while there is no warning (`NothingToFix`).
- **"https not required"** compares with `IOptions<SecurityOptions>` (the value since start: the cookie policy and
  HSTS are set up then), not the monitor: a value saved on the installation page counts after the restart.
- **ffmpeg's age** comes from the last year of its `Copyright (c) 2000-2024` line, read once with the version
  (`Ffmpeg.GetSourceYearAsync`). Distributions patch old versions, so it is a notice. The image's ffmpeg is 8.0.1
  (2025) since H1 (Ubuntu 26.04; 6.1 of 2023 before): no notice there until 2027
  ([docker](../environment/docker.md#base-system-h1-2026-12-07)).
- **Texts** are the client's (`exposure-texts.ts`, translated): the server sends ids, a detail and the setting; an
  id the client doesn't know is left out, so the server may add one first.
- **Log at start** (`LogAtStart`, Program.cs): the configuration items of an External server, as security warnings.
- **Help link:** `docs/administration/internet.md` ("Putting SFE on the internet", `EXPOSURE_HELP`): the checklist,
  each proxy's block (the same as `agents/tools/proxy-check/`'s configurations: change both), CDN, fail2ban, firewall.
- **`local-name`** (notice, External only since the name is announced only there): from `LocalNameStatus`, while
  announced or starting; links to the installation page like `https-not-required` ([local-name](local-name.md)).
- **`shares-on`** (notice: the spaces with public links on) and **`shares-without-https`** (warning, links to "Use
  https only…"): `SharesItems`, fed by `SharedSpaces.NamesOnAsync` in `GetExposureAsync`, as WebDAV's two items;
  `shares-on` links to Spaces & accounts › Public link settings ([public-shares](public-shares.md)).
- **`proxy-sign-in-on`** (notice, the user header), **`proxy-sign-in-no-proxy`** and **`proxy-sign-in-broad`**
  (warnings): `ProxySignInItems`, fed in `GetExposureAsync` with the server settings and `TrustedPeers`; they link to
  System › Proxy sign-in ([proxy-sign-in](proxy-sign-in.md)).
- **`metrics-token`** (notice, in `ConfigurationItems`: also logged at start): the metrics page on with a token it
  accepts (≥ 16), read from `IConfiguration` (no new dependency); without a token it answers this computer only, so
  no item ([health-and-metrics](health-and-metrics.md)).
- **Adding an item:** a constant in `ExposureCheck`, its line in `List` (with its level and setting), its sentence in
  `exposure-texts.ts`, the route's description, the user docs' list, a test in `ExposureCheckTests`.
