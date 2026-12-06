# Public shares: threats and answers

Status: **built** (A1.2, 2026-12-06; A1.5 the same day): tests in `tests/Sfe.Tests/Sharing/SharedSecurityTests`
and `SharedRouteTests` unless the table says otherwise; the guest page's request list is checked by e2e
`specs/share.spec.ts` (A1.3); the exposure items, and the guests' routes attacked through the documented proxy
(`shares.sh` of [security-check](../../tools/security-check/README.md)), by A1.5. The design:
[public-shares](public-shares.md). Rules it keeps: [security](../development/security.md); the open-internet audit and
its checklist:
[security-audit-2026-12](../development/security-audit-2026-12.md). Shares are the first content SFE gives to people
with no account on purpose: the next security audit gets a section on them (its line is in the audit note's
"For the next audit").

| Threat | Answer | Test (A1.2 unless said) |
|---|---|---|
| **Enumeration** of tokens or ids | 192 random bits; the id never in a given link; an unknown lookup costs a zero-hash compare; wrong tokens counted per address (`SignInThrottle`, IPv6 by /64, as access tokens), then that address waits; an id in a route needs that share's pass cookie | many wrong tokens from one address and one /64; an id without or with another share's cookie: 404 |
| **Brute force of a password** | `PasswordHashing` (210 000 rounds) behind a limit per address and share (5 tries, then waits as sign-ins do) and a server-wide queue of 2 checks at once (CPU); never a lock of the share for everyone (an attacker would close it to the real guests); `LogSecurityWarning` | tries past the limit wait; another address still opens; the password never in a log line or answer |
| **Weak share passwords** | at least 8 characters and not in the common list (`PasswordRules` without the account-name checks); `Shares:RequirePassword` per space | refused weak password |
| **Path traversal** through the share routes | the relative path joined to the target by `LibraryPaths`, canonical (`..`, `\`, encoded separators, trailing dots, 8.3 names, `::$DATA`) and real (links, junctions) both at or below the target; `ServerFiles` and `.sfe` refused; sub-folders only with the option | the path list of security.md against `items`, `raw`, `thumbnail`, `zip`; a junction inside the shared folder leading out |
| **A link outliving its owner's rights** | every request evaluates the owner now (§3): disabled, deleted, out of the space, `files.share` / `files.view` / `files.download` lost, a folder rule made later, rights disabled by the server: the link stops | each case, then the right given back (works again, except deleted) |
| **A link outliving its target**, a new file under the old name | ended on delete through SFE, on a request finding it gone, on the scan dropping it; never revived | delete, trash and restore, deleted outside SFE then made again |
| **Shares on a server becoming Local** or turned off in the space | 404 for every share; rows kept | Local mode test; setting off then on |
| **Content run as the app** (HTML, SVG, XML, scripts) | `ServeFile`: sandbox CSP `FilePolicy`, attachment outside media, safe types, `.NeverRunByPages()`; zips are attachments | `.html`, `.svg`, polyglot and `.js` loaded as a script through `raw` (`LibraryContentTests` style) |
| **Hot-linking, bandwidth** | CORP `same-origin` (other sites' pages can't load the files); the pass cookie `SameSite=Strict` (not sent from another site); `media` limits per address and per share; zips 2 per address, 4 per share; download limit per share | a cross-site `<img>` gets no file; a flood waits |
| **CSRF and the visitor's session** | `open` is a POST needing `X-SFE-Request`; share routes never read the session or `sfe.guest` cookies, so a signed-in visitor gets nothing more and a share page can't act as them; the guest page calls only `api/v1/shared/*` | a signed-in visitor on a share of a folder they can't see; the e2e request list (A1.3) |
| **The token leaking** | in the fragment only (not in logs, `Referer` or link previews); posted once; logs name `<lookup>` or `share #id`; `Referrer-Policy: same-origin`; owners can give a new address | grep of the log store and problem answers after wrong and right tokens |
| **A cookie stolen or kept** | HttpOnly, path-scoped to one share, 12 hours, ended by a new password or address or the end of the share (`PassStamp`) | old cookie after each of those: 404 |
| **A search share showing later files** | search shares are frozen into items at creation | a file added after the share is not listed |
| **Scale abuse** (a huge folder, many items) | listings paged from the shared snapshot (≤ 200 a page), items capped (1 000), nothing per request proportional to a folder ([scale](../development/scale.md)) | a folder of 100 000 files pages |
| **Robots and indexing** | `X-Robots-Tag: noindex, nofollow`; the token is not in the path, so a crawler fetching the page gets an empty shell | header present |
| **Information in answers** | fixed sentences; the same 404 for unknown, ended, expired, paused, hidden; no version, path or exception text | `VersionDisclosureTests` style for `shared/*` |
| **Exposure** | `shares-without-https` warning, `shares-on` notice; the docs' internet checklist names the setting | `ExposureCheckTests`, `ShareExposureTests` (A1.5) |

Known limits, said in the user docs: "view only" is not copy protection (what a browser shows can be saved); the
download count is per request, not per person; whoever has the link (and password) is the guest, so a forwarded
link works for anyone until it ends.

## Tested (A1.2)

`SharedSecurityTests`: ended, expired, new address, new password (old pass and old link: 404); shares off then on,
`files.share` lost then given back, a folder rule hiding the target, the owner disabled then enabled, the owner out of
the space (paused: 404, never ended); the target deleted outside SFE then made again (ended `Missing`, still 404);
`..`, `\`, encoded `..`, `::$DATA`, a drive, a UNC path, NUL, `.sfe` against `items`, `raw`, `thumbnail`, `zip`; a
junction inside the shared folder leading out (listing, file, zip, the zip's note naming it from the share); another
share's id, this pass renamed for it, a forged pass, the pass copied to another client (works: the pass is the key);
a signed-in visitor and the server administrator without a pass (404), with `X-SFE-Tenant` of another space (no
change); Local mode (404 here, 403 `local-only` elsewhere); wrong tokens from one address and one /64 (429 after 5),
another address fine, the secret never in the log; 5 wrong passwords then the right one (429), another address
opens, no password in the log; the headers of a summary, a listing, a file, a 404, an unknown share, a refused open
and the `/share` page, with a data server set; `.html`, `.svg`, `.xml`, `.js` and a polyglot through `raw`
(sandboxed attachment, `nosniff`, 404 as a script). `SharedRouteTests`: every option, the counters, 450 files paged.
Not tested by a route test: the flood limits (`share-media`, `ShareGates`; by review), the 2 password checks at once
(by review).
