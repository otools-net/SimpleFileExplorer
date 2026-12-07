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

## Links that receive files (A2.1)

Threats added by [file-drop](file-drop.md); tests in `SharedDropTests`, `SharedDropSecurityTests`, and through the
proxy in `shares.sh`.

| Threat | Answer | Test |
|---|---|---|
| **The folder listed or read** through a drop link (names, counts, sizes, previews) | the gate refuses every reading route by kind (`SharedUse.Read`), `SharedScope.Resolve` is null for a drop; the summary has no file, no item count, no total left; uploads answer only `id`, `size`, `received` | every guest route (`items`, `raw`, `thumbnail`, `zip`, `epub`) 404 with nothing named; the open answer and a 409 chunk name no path |
| **A name leaving the folder** or meaning another file (`..`, `/`, `\`, drive, UNC, `::$DATA`, NUL, device names, trailing dot, 8.3 short names) | one name only, checked with Windows' rules on every system, `~digit` refused; `UploadPlaces` resolves and refuses protected places; `DropAccess` allows the link's folder only | each name: 400, nothing written anywhere |
| **Overwriting a file**, or learning that a name exists | always keep both; the finish answers 204 either way; no `check` route | a name taken twice: the file there unchanged, three files, same answers |
| **Filling the disk** (the total passed by uploads at once, many tiny files, abandoned uploads) | a total per link, counting unfinished uploads at their full size under one lock per link; 10 000 files per link; 20 unfinished per link; abandoned parts swept (48 h) and their room freed; the space's free-space margin as every upload | 8 starts at once of 3 KB against 10 KB: 3 pass; cancel frees room; sweep frees room |
| **Chunks past the size**, or to another link's upload | `UploadChunks` refuses bytes past the size given; an upload answers only through its own link (`ShareId`), never through the owner's routes | 400; 404 through another link, a reading link and `files/uploads` |
| **A link outliving the owner's right to upload** | the scope of a drop link needs the owner's `files.upload` at the folder at every request (summary too); the finish checks again | right lost then back, a folder rule read-only then removed; chunks of a file under way stop |
| **Flooding** | `share-drop` 240 a minute per address, `share-drop-chunks` 4 at once per address, 8 chunks at once per link | by review |
| **Partial files seen** | parts in the work folder, never in the target; never in an account's upload list | not listed; only `all=true` shows them |

## Links to a collection (A3.3)

Tests in `SharedCollectionSecurityTests`, `SharedCollectionTests`, and through the proxy in `shares.sh`.

| Threat | Answer | Test |
|---|---|---|
| **A file outside the owner's rights** shown through the collection (a folder rule made later, a right lost) | every page and file request filters by the owner's folder rules now (SQL), then checks `files.view` and `files.share` at each file; `files.share` lost or the owner disabled pauses the link (gate, as A1) | a folder rule hiding a file: gone from the list and the count, its id 404; right lost then back |
| **Files of other collections or of the library** asked by id | a file answers only when it is an item of the link's collection now and passes the checks; one 404 for everything else | ids of another collection's files on `items`, `raw`, `thumbnail`, `zip` |
| **Enumeration of file ids** | ids are not secret, but an id answers only for the collection's files; every request needs the link's pass | ids 0–60 guessed: only the collection's answer |
| **Paths and folder names leaking** | guests name files by id; answers give names only; the zip has file names only (` (2)` for repeats) | paths, `id/x`, `-id` on every route: 404; no folder in the list or the zip |
| **Someone else's collection shared** | only the collection's owner may make the link (private: 404, shared with the space: 400) | `OnlyTheCollectionsOwnerSharesIt` |
| **A link outliving its collection**, or another collection taking its id | deleting ends it (`Deleted`); a request finding it gone or owned by another account ends it (`Missing`); never revived | delete through the route, and in the database |
| **Scale** (a collection of 10 000 files) | pages of 200 by key, a count bounded by the collection's cap; the zip bounded by `Archives` (10 000 items, the space's zip size) | 205 files paged; a zip over the size refused |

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
