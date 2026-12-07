# Public shares (links for people without an account)

Status: **built** (2026-12-06): A1.1 (data and owner API), A1.2 (guests' routes), A1.3 (guest page), A1.3b
(preview), A1.4 (share dialog and lists) and A1.5 (settings page, exposure check, security check, docs)
([02-sharing](../development/feature-epic-2026-12/02-sharing.md)); what was built and where it bent: "Built" below.
Links that receive files (A2.1, `Kind = Drop`): [file-drop](file-drop.md). Links to a collection (A3.3,
`Kind = Collection`): "Built (A3.3)" below and [collections](collections.md).
Threats and their answers: [public-shares-security](public-shares-security.md). Code it builds on: `ShareLink` / `ShareLinkStore` and
`FileLinkEndpoints.SharedAsync` ([external-player](external-player.md)), `AccessTokenSecret`
([access-tokens](access-tokens.md)), `PasswordHashing`, `FolderChecks` / `AccessState`
([folder-access](folder-access.md)), `LibraryEndpoints.ServeFile`, `Archives` ([archives](archives.md)), `PathMoves`
([path-moves](path-moves.md)),
`SecurityHeaders`, `RequestLimits`, `SignInThrottle`, `ExposureCheck`, `FILE_SOURCE` (`formats/file-source.ts`).

A share is a link an account gives out so that someone with no account sees a file, a folder or a chosen set of
items, with options (expiry, password, download limit, downloads allowed, sub-folders shown). It leaves room for A2
(upload-only links) and A3 (a collection shared as one link). Clean room: behaviour seen in other apps, built from
SFE's code only ([clean-room](../development/clean-room.md)).

## 1. Data: two new tables in the accounts database

**Not an extension of `ShareLinks`** (the plan said extend; changed here): those rows are the external player's
(token made by Data Protection, expiry required and at most 7 days, swept a day after it, a nullable maker for
visitors, right `files.external`). A share has another token, an optional expiry, options and counters; mixing them
would make every query of `ShareLinkStore` filter a kind and put an audited path at risk. External-player links stay
exactly as they are. "My account › Share links" shows both lists.

`PublicShares` (`AccessDbContext`, schema `SFE` / `sfe`):

| Column | Notes |
|---|---|
| `Id` long | never in a URL given out (it would tell how many exist); in the pass cookie and API paths after opening |
| `TenantId`, `UserId` | the space and the owner; both FK cascade (as `ShareLinks`: an account or space deleted takes its shares) |
| `Kind` string(16) | `File`, `Folder`, `Items` (a selection, or a search's results frozen), `Drop` (A2), `Collection` (A3.3) |
| `CollectionId` int null | A3.3: the collection's id in the space's index (no FK); index (`TenantId`, `CollectionId`) |
| `Path` string(260) null | the target of `File`/`Folder`; for `Items` null (the items' rows hold the paths) |
| `Label` string(200) null | the title the guest sees; the target's name when null |
| `Lookup` string(11), `SecretHash` binary(32) | the token's two parts (§2); unique index on `Lookup` |
| `SecretProtected` string null | the secret under Data Protection (purpose `Sfe.PublicShare.v1`) so the owner can copy the link again; null once the keys are lost (then "New address") |
| `PasswordHash` string null | `PasswordHashing` (PBKDF2-SHA512, 210 000 rounds, the accounts' format) |
| `PassStamp` int | changed by a new password, new address or revocation: every guest's pass cookie ends |
| `AllowDownload`, `ShowSubfolders` bool | the options (A2 added the kind `Drop` and nullable `Drop…` columns, migration `PublicShareDrops`: [file-drop](file-drop.md)) |
| `DownloadLimit` int null, `DownloadCount` int | counted as in §4 |
| `OpenCount` int, `LastOpened` datetime null | shown to the owner; written at most once a minute per share |
| `Created`, `Expires` null, `Ended` null, `EndReason` string(16) null | ended: `Revoked`, `Deleted`, `Missing` |

`PublicShareItems`: `ShareId` (FK cascade), `Position` int, `Path` string(260); key (`ShareId`, `Position`). At most
`Shares:MaxItems` (1 000) per share. Indexes: `PublicShares` (`UserId`, `Id`), (`TenantId`, `Id`), `Expires`.

- **By path, not by index id.** The accounts database can't reference a space's index; files not scanned yet have no
  id; folder rules and quick links are already path-keyed in the same database and follow moves the same way.
- **Follows renames:** `PathMoves` gets a step (as quick links) rewriting `Path` of both tables `InTree(from)`.
- **Dies with its target:** a delete or trash through SFE ends the shares at or below it (`Deleted`); a request
  finding the target gone ends it (`Missing`), so a file made later under the same name is never served by an old
  link; the scan's missing-file sweep does the same for the folders it drops. A restore from the trash doesn't revive
  it. Removing one item of an `Items` share drops that row only.
- **Search shares are frozen:** "Share these results" stores the results' paths as `Items` at that moment (the cap
  above). A live search would show files added later, which the owner never chose, and cost a search per guest
  request.
- **Migration:** new tables only: `AccessMigrations/<ts>_PublicShares` (SQL Server) and the same name for PostgreSQL;
  SQLite by `AddMissingSqliteObjectsAsync` (tables and indexes). Upgrade test: an access database of 2.x without the
  tables, external-player links still working. `ExpiredRowSweep` also removes shares ended or expired for 30 days.

## 2. Token

- Same shape as access tokens (`AccessTokenSecret`): an 8-byte random **lookup** (11 base64url characters) and a
  24-byte random **secret** (32 characters): 43 characters, 192 bits that matter. Only the secret's SHA-256 is kept
  (plus its protected copy); compared with `FixedTimeEquals`; an unknown lookup compared with a zero hash.
- **The link is `<app>/share#<token>`**, not `/s/<token>`: the client's routes are one level deep so that
  `<base href="./">` holds under a virtual directory (`app.routes.ts`), and a fragment is never sent to the server,
  so the token stays out of proxy and server logs, `Referer` and link-preview fetches of chat apps.
- The guest page posts the token once (`open`, §4) and gets a pass cookie; later requests carry the share's id and
  the cookie, never the token. Logs and problem answers name a share `share #<id>` or `<lookup>`, never the secret.
- Revocation: `Ended` set and `PassStamp` changed (open pages stop at their next request). "New address" makes a new
  lookup and secret for the same share (the old link dies, options and counters stay).

## 3. Access check, on every request

A guest request is answered as **the owner, now**, narrowed to the share:

1. The row: not ended, not expired, `PassStamp` equal to the cookie's; kept in memory ≤ 10 s by id, dropped by the
   owner's changes (as `AccessTokens.FindAsync` with `AccessChanges.Version`).
2. The space: `Shares:Enabled` on (library level of the settings; off by default, a server-level lock may forbid it);
   the server not in **Local mode** (there every share route answers 404, the setting shows "Only in External mode";
   rows are kept for a return to External).
3. The owner: account enabled (`GetSessionUserAsync`), still in the space; `RightsEvaluator` for the owner gives
   `files.share` and `files.view` at the target, and at each path asked (`AccessState(null, null, access).Check`,
   folder rules as they are now, canonical and real paths). Downloads and zips also need `files.download` there and
   `AllowDownload`. Losing any of these stops the link (kept, shown as paused to the owner), it never widens.
   A new password of the owner does **not** end shares (they are deliberate and revocable; a disabled or deleted
   account does).
4. The path: relative to the target (`Folder`) or one of the items (`Items`); resolved with `LibraryPaths`, must stay
   at or below it after `TryResolve` and `RealPath`, never `ServerFiles`, never `.sfe`; sub-folders only with
   `ShowSubfolders`. Hidden or missing → 404, same answer as an unknown share.

The visitor's own session cookie, if any, is ignored by these routes (`CurrentAccess` is never asked), and the Guests
group (`AnonymousGuests`) plays no part.

## 4. Anonymous routes (`api/v1/shared`)

Under `/api`, so `RequestGuard` keeps applying (update waited for, setup, Local mode, `X-SFE-Request` on POST). Each
is `.AllowAnonymous()` with its line in `AnonymousRouteTests`, `.FolderScoped("owner's files.view under the share")`,
takes the tenant from the row (as `files/shared` through `TenantRegistry`), not from `TenantMiddleware`.

| Route | Does | Limit |
|---|---|---|
| `POST shared/open {token, password?}` | checks token and password; sets the pass cookie; answers id, label, kind, options, `needsPassword` | `share-open` per address; wrong passwords per address and share (security doc) |
| `GET shared/{id}` | the share's summary (target name, counts, options) | pass |
| `GET shared/{id}/items?path=&from=` | one page (≤ 200) of a folder (the `LibraryBrowser` snapshot, owner's `ListingFilter`) or of the items (by `Position`) | pass |
| `GET shared/{id}/raw?path=&download=` | `LibraryEndpoints.ServeFile`: ranges, sandbox CSP, attachment outside media; `.NeverRunByPages()` | pass, `media` per address and per share |
| `GET shared/{id}/epub/{book}/{**entry}` | a book's files as `files/epub` (`EpubEndpoints.ServeEntryAsync`); `book` = base64url of the guest path, `-` for a file share | pass, `media` |
| `GET shared/{id}/thumbnail?path=` | `ThumbnailService` of the space | `media` |
| `GET shared/{id}/zip?path=` | `Archives.Plan` + `WriteAsync` streamed, with an `IArchiveAccess` over the owner narrowed to the share | 2 per address, 4 per share at once |

- **Pass cookie** `sfe.share.<id>`: Data Protection over id, `PassStamp`, issued at;
  `Path=<PathBase>/api/v1/shared/<id>`, HttpOnly, `SameSite=Strict`, Secure on https; 12 hours, then `open` again
  (the page does it from the fragment).
- **Download count:** a `download=true` raw request without `Range` or starting at byte 0, and each zip, increments
  `DownloadCount` with `ExecuteUpdate … where count < limit`; downloads refused (410) once reached, viewing goes on.
  Views and streams don't count.
  Without `AllowDownload`, raw answers inline only for what a viewer shows; it is not copy protection, and the
  dialog says so.
- **Headers:** `SecurityHeaders` as everywhere (CSP, CORP `same-origin`, COOP, `Referrer-Policy: same-origin`);
  `Cache-Control: private, no-store` on listings and summaries, `private` on raw files and thumbnails (no shared
  proxy keeps them); `X-Robots-Tag: noindex, nofollow` on the `share` page and every shared answer.
- No transcoding, probes, trickplay, text decoding, tags or search for guests in A1 (text views read `raw`, with a
  size cap).
- Problem answers: fixed sentences; unknown, ended, expired, paused and hidden all answer the same 404 (`shareGone`).

## 5. Guest page

- Route `share` (lazy, one level), reads the token from `location.hash`, opens, then shows a password form, the
  listing or the single file. A component of its own over a `SharedApi` (plain `HttpClient` to `api/v1/shared/*`):
  it injects neither `Api` nor `ConfigService` nor `ListingStore`, so no app route is called and no 401 sends the
  guest to the sign-in page. An e2e test asserts the page's requests are `share`, static files and
  `api/v1/shared/*` only.
- Reuses: the format views through `FILE_SOURCE` (a share `FileSource`: `original`/`download` give the shared URLs,
  `textFile` reads `raw`), picture zoom and gestures, `<video>`/audio elements, the grid/list item styles, icons. Not
  the full `ViewerComponent` (bound to `ListingStore`, tags, trickplay, menus): a small guest viewer with previous /
  next, download by option.
- No sidebar, search, menus, palette, shortcut sheet, notifications or sign-in notices: the root `App` keeps those
  inert on this route (`NewSignInNotices` waits for `ConfigService.user`, never loaded here).
- Phones: one column, swipe in the viewer, a sticky "Download all" when allowed. Fully local (no external URL); the
  chunk stays out of the initial bundle ([bundle-size](../development/bundle-size.md)).
- Texts to write (`user-texts` skill): password page, gone page, expired, limit reached, "view only" note, empty
  folder, the page title.

## 6. Owner side and rights

- **`files.share`** (new, `since` Revision + 1): space scope, `Kind = Write` (it publishes rows others use: the
  right-kinds rule for own data; the plan said Read), `AtFolder = Read`, not `GuestAllowed`; default groups:
  Administrators and Users (open question 1). Inert while the space's shares are off.
- **`shares.manage`** (new): space scope, Write, Administrators: see and end every share of the space (server
  administrators: every space). The list shows only paths the administrator sees (`Seen`).
- Owner routes `api/v1/me/shares`: `POST` (target or items, options), `GET` (keyset pages of 50), `PATCH {id}`
  (options, password, expiry, new address), `DELETE {id}`; refused 409 `shares-off` while the space's shares are off.
  Administrators: `GET/DELETE api/v1/access/shares[/{id}]`; the existing "Revoke the links it gave"
  (`access/users/{id}/share-links`) also ends that account's shares.
- **Share dialog** ("Share…": item menu, folder menu, selection bar, search results "Share these results"):
  expiry (1 day, 7, 30 by default, never, a date; capped by `Shares:MaxDays`), password, allow downloads, show
  sub-folders (folders), download limit, label; then the link with Copy and the QR code (QW4).
- **My account › Share links:** a "Public links" list above the player links: target, status (working, expired,
  paused and why, target gone), opens, downloads, Copy, Change, End. Administration › the space › "Public links"
  for `shares.manage`.

## 7. Settings, exposure, logs

- Library-level keys (server level for defaults and locks, [settings-levels](settings-levels.md)):
  `Shares:Enabled` (false), `Shares:MaxDays` (0 = no maximum; applies when a link is made or changed),
  `Shares:RequirePassword` (false), `Shares:MaxItems` (1 000). `onlyIn` External. Turning shares off pauses every link
  of the space; turning them on again says how many come back.
- Exposure check: `shares-on` (notice: spaces with shares on), `shares-without-https` (warning: shares on while https
  is not required). Both listed in the user docs' exposure list.
- Log: share made, changed, ended (`LogInformation`, owner, `share #id`, path); wrong passwords, throttled opens,
  administrators ending others' shares (`LogSecurityWarning`, address, `share #id`). Opens and downloads are counted,
  not logged one by one.
- Owner notifications (limit reached, A2's files received) need a server-side store: today's notification centre
  lives in the browser only. A2 keeps the counts on the row (`DroppedFiles`, `DropsTold`) and the browser takes
  them ([file-drop](file-drop.md)); "limit reached" is still not told.

## 8. Steps (one session each)

- **A1.1 Data and owner API:** tables and migrations (3 providers, upgrade test), `PublicShareStore`, token, rights,
  settings keys, owner and administrator routes, `PathMoves` step, ending on delete, sweep. Tests: create/list/change/
  end, items cap, refused while off, rename followed, delete ends, a 2.x database upgraded, player links unchanged.
- **A1.2 Anonymous routes:** §3 and §4, throttles, cookie, logs, OpenAPI baseline. Tests: every option, ended /
  expired / limit / paused (shares off, right lost, folder rule, account disabled), traversal and links out of the
  target, another share's id with this cookie, a signed-in visitor gets nothing more, Local mode, anonymous list.
- **A1.3 Guest page:** route, `SharedApi`, share `FileSource`, guest viewer, password and gone pages; unit tests and
  e2e (desktop and phone) including the request-list check.
- **A1.4 Share dialog and lists:** dialog, My account list, administrators' list, QR. Unit and e2e tests.
- **A1.5 Settings, exposure, docs:** settings UI, exposure items, `docs/user-guide/sharing.md` and administration
  pages with screenshots, the security-check tool extended (§ threats), a line for the next audit.

## Gotchas found while designing

- `TenantMiddleware` and `RequestLimits.Caller` key by the session's account: share routes take the space from the
  row and key limits by address and share, or a signed-in visitor would be counted (and served) as themselves.
- `ArchiveLinks` bind a one-time zip link to the caller in memory: guests get a direct `GET zip` under the pass
  cookie instead, with an `IArchiveAccess` over the owner narrowed to the share.
- `PathMoves` sees only moves made by SFE; a rename outside it ends the share (`Missing`): no identity to relink by.

## Built (A1.1)

Code: entities `PublicShare`, `PublicShareItem`, `PublicShareKind`, `PublicShareEndReason`, model
`AccessDbContext.Shares.cs`, migrations `<ts>_PublicShares` (both folders); `Core/Access/Sharing/`
(`PublicShareToken`, `PublicShareStore`, `PublicShareQueries`, `PublicShareViews`, `PublicShareRules`,
`PublicShareTargets`, `LibraryShareEndings`, `IPublicShareProtector`), `ShareRights`, `ShareOptions` /
`ShareSettings`; `Api/Endpoints/Sharing/` (`PublicShareEndpoints`, `PublicShareAdminEndpoints`, `ShareTargets`),
`Security/ProtectedSecrets/PublicShareSecrets`. Tests: `tests/Sfe.Tests/Sharing/`.

- Token: `lookup` + `secret` concatenated, no separator (43 characters of base64url); characters outside the
  alphabet are refused before decoding (`Base64Url.TryDecodeFromChars` **throws** on them, it doesn't return false).
- Owner routes also have `GET me/shares/{id}` (the share with its items, for the change dialog). The list holds ended
  and expired shares until the sweep (30 days), with `status`; `link` (`share#<token>`) only for the owner.
- `shares-off` (409) refuses `POST` and `PATCH` only; listing and ending always work. Local mode counts as off.
- Administrators: `GET access/shares` lists the current space (`allSpaces=true`: every space, server administrators
  only), leaving out shares of paths the caller doesn't see; `DELETE access/shares/{id}`. "Revoke the links it gave"
  answers the player links revoked plus the shares ended.
- Settings keys `shares.enabled|maxDays|requirePassword|maxItems` (library level), right **`shares.manage`** (the
  design named none: those who see and end the space's links turn them on).
- Refused targets: the library root (a share of the whole library), the work folder, anything the owner can't
  `files.view` and `files.share` (folder rules, real path too). The same path twice in `paths` counts once.
- A search share runs the search once with `MaxItems + 1` and refuses more than `MaxItems` (400) rather than cutting
  it; only results the owner may share are kept.
- Ending: `Trash.MoveInAsync` / `DeleteForGoodAsync` (every delete through SFE: routes, duplicates, replaced files,
  transfers) call `TrashChanges.ItemGoneAsync` (`Deleted`); a scan keeps the folders it drops in
  `ScanProgress.DroppedFolders` and ends their shares when it finishes, cancelled or not (`Missing`). Files dropped
  one by one by a scan are not ended there: A1.2 ends a share whose target a request finds gone
  (`PublicShareTargets.EndMissingAsync`).
- `PathMoves` step "public shares" (`AccountPathMoves.MoveSharesAsync`): rows found by `LIKE` on the path (ignores
  case on every provider, `SearchPredicateBuilder.EscapeLike`), then checked as the host compares paths; never the
  whole space's rows. Ended shares keep their paths.
- Every change moves `AccessChanges.Version`: the cache of A1.2 keys on it.
- Seams for A1.2: `PublicShareToken.TryParse` / `Matches` / `NoHash`, `PublicShare.PassStamp`, `OpenCount` /
  `LastOpened` / `DownloadCount` columns (nothing writes them yet), `PublicShareTargets.EndMissingAsync`,
  `PublicShareServices.SharesOn`.

## 9. Open questions for the owner

1. Who gets `files.share` when a space turns shares on? **Recommended:** Administrators and Users by default (the
   space switch is the deliberate step); Guests never.
2. Links that never expire? **Recommended:** allowed unless `Shares:MaxDays` is set; the dialog proposes 30 days.
3. Video converted on the fly (ffmpeg) for guests? **Recommended:** not in A1 (raw and thumbnails only); a later
   opt-in per space with its own limit.
4. `share#<token>` instead of the plan's `/s/<token>`? **Recommended:** yes (§2: relative base, token out of logs).
5. A direct download address (curl, no page) for single-file shares? **Recommended:** not in A1; the token would
   sit in URLs and logs again.

**Answered by the owner (2026-12-06), as recommended:** `files.share` for Administrators and Users once a space
turns shares on (never Guests); links without expiry allowed, the dialog proposing 30 days, unless `Shares:MaxDays`
is set; links are `<app>/share#<token>`; no video conversion for guests and no direct download address in A1 (both
may come later).

## Built (A1.2)

Code: `Core/Access/Sharing/PublicShareGuests` (`GuestShare`: rows by token or id, cached 10 s and per
`AccessChanges.Version`; opens written once a minute; downloads counted by `ExecuteUpdate … DownloadCount <
DownloadLimit`); `Api/Endpoints/Sharing/` `SharedEndpoints` (+ `.Files`, `.Zip`), `SharedSpaces` (space and owner),
`SharedGate` (pass, open, target), `SharedScope` (paths), `SharedOpening` (token, password, throttles),
`SharedListings`, `SharedArchiveAccess`, `SharedProblems`; `Security/ProtectedSecrets/SharePasses` (the cookie),
`Security/RateLimits/SharedLimits`, `ShareGates`. Tests: `tests/Sfe.Tests/Sharing/SharedRouteTests`,
`SharedSecurityTests` (base `SharedTestBase`, `GuestClient`).

- Routes as §4 (`OpenPublicShare`, `GetPublicShare`, `GetPublicShareItems`, `GetPublicShareFile`,
  `GetPublicShareThumbnail`, `DownloadPublicShareZip`), one group: `AllowAnonymous`, `RightMetadata(files.share)`,
  `FolderScoped`. `open` without a needed password answers only `{needsPassword: true}` (no name, no cookie).
- **Paths for guests:** relative to the shared folder; a share of items names an item by its **position**
  (`3`, `3/sub/x.jpg`; an empty path lists the items), as names may repeat. A share of one file takes only an empty
  path.
- **Pipeline:** `ApiRoutes.IsShared` (`/api/v1/shared`): `TenantMiddleware` skips it (no session space, no 409 from
  `X-SFE-Tenant`, no library services in the request: handlers take them from `SharedScope.Library`);
  `SecondStepGuard` and `PasswordChangeGuard` let it through (a signed-in visitor gets the same, never less);
  `SecurityHeaders` adds `X-Robots-Tag`, CORP `same-origin` even with a data server, and `private, no-store` when a
  route set no `Cache-Control` (files and thumbnails say `private`; pictures keep `ServeFile`'s `no-store`). The
  `/share` page gets the same headers. `RequestGuard` still applies (Local mode: 403 `local-only` from another
  computer, 404 on its own).
- **Problems:** 404 `share-gone` (one sentence for unknown, ended, expired, paused, hidden, outside), 403
  `wrong-password`, 403 `downloads-off`, 410 `download-limit`, 429 (throttled, busy). Shares never answer 401/403 for
  the visitor's own session.
- **Downloads counted:** raw with `download=true` (since A1.3b; A1.2 also counted types served as attachments, PDF…),
  when the answer holds the file's first byte (no `Range`, a range from 0, a suffix as long as the file, several ranges: ASP.NET serves
  those whole); each zip. A single later range (a download resumed) doesn't count, but is refused (410) once the
  limit is reached. Without `AllowDownload` such requests are 403; reading without `download` always works and never
  counts.
- **Limits:** `share-open` 30 a minute per address; `share-media` 8 at once per address (500 queued) on raw and
  thumbnails, plus 24 at once per share (`ShareGates`, 30 s wait, then 429); zips 2 per address and 4 per share at
  once (refused at once). Wrong tokens: `SignInThrottle` per lookup and address-wide once per new lookup (×4), as
  access tokens; wrong passwords per address and share (5, then `LockoutMinutes`); 2 password checks at once on the
  server (a `SemaphoreSlim` queue).
- **Target gone:** a folder or file share whose target is missing from a folder that exists ends `Missing`
  (`EndMissingAsync`, logged); a missing drive (parent folder missing too) ends nothing. An item of an items share
  that is gone is only left out.
- **Without sub-folders:** listings skip the folders (a second `LibraryBrowser.List` from `DirectoryCount`, the same
  snapshot), a path is the target or one of its own files, also where a link really leads; zips leave sub-folders out
  (`SharedArchiveAccess`, Hidden).
- **Zip note:** `IArchiveAccess.Shown` (default: the path as it is) names left-out paths from the share's target or
  item, never the folders above it. Zip name: the share's title for the whole share, else "Shared files.zip" for items,
  else the plan's name.
- Logs: wrong links (`share-token`, the lookup part only), wrong passwords and throttled openings
  (`LogSecurityWarning`, address and `share #id`), a target found gone (`LogInformation`). Opens and downloads are
  counted, not logged.
- Seams for A1.3: `SharedOpened`, `SharedSummary` (`name`, `kind`, options, `downloadsLeft`, `expires`, `itemCount`,
  `file` for a file share), `SharedItemPage` (`items`, `total`, `next`), `SharedItem.path` to pass back as `path`;
  thumbnails at `shared/{id}/thumbnail?path=`; the pass is a cookie the page never reads (HttpOnly): after 12 hours
  routes answer 404 and the page opens again from the fragment (a password again). For A1.5: the exposure items and
  the security-check tool don't know shares yet.

## Built (A1.3)

Code: client `app/share/` — `SharePageComponent` (route `share`, lazy, `canActivate` links the `share` style bundle,
`styles/share.css`, `"inject": false`), `SharedApi` (`HttpClient` to `api/v1/shared/*` only; the token only in the
body of `open`), `ShareSession` (states `opening|password|ready|gone|busy|error`; `call()` opens again once on a 404,
password asked again: `passwordReason` `again`), `ShareFolder` (pages, trail of folders opened), `ShareItemsComponent`
(tiles / lines with the library's classes, no store), `ShareViewerComponent` (dialog `.viewer.share-viewer`:
`PictureZoom`, `StageGestures`, `PinchGesture`, the app's video and audio players, format views through
`NgComponentOutlet` with `FILE_SOURCE` = `sharedFileSource` and `FILE_VIEW_HOST`), `share-text-file.ts` (decoding as
`TextCodec`, 10 MB cap), `share-address.ts` (`isSharePage`, `shareTokenOf`). Root: `App.guestPage` keeps the keys,
palette, sheet (and its prefetch) and `NewSignInNotices` off. Tests: `app/share/*.spec.ts`, e2e `specs/share.spec.ts`
(every phone; `@smoke` checks the requests). Screenshots: `run.mjs` scene `share-page` (a second app in External mode
on a copy of the database). User docs: `docs/user-guide/sharing.md`.

- **Formats for guests** (`guestFormatOf`): see "Built (A1.3b)" (A1.3 showed documents only with downloads on).
- `PdfViewComponent` waits for the configuration only for a library file (`fileSource.library`): the guest page
  never loads it. The format views still inject `ConfigService`/`Api`, unloaded here: nothing they call at load.
- Seams for A1.4: the link is `share#<token>` relative to the app; the page needs no other route. The download count
  is read again 1.5 s after a download link is clicked (`ShareSession.refresh`).
- e2e: guests are the default `page` with its cookies cleared, each test with its own `X-Forwarded-For` (10.x: the
  app trusts this computer's proxy), so the `share-open` limit (30 a minute per address) never joins workers;
  shares made by an `admin` request context after `PATCH settings shares.enabled`. Tiles are tapped with
  `tapWhenSettled` (WebKit sent the tap after the scroll elsewhere).
- Bundle: first download +0.7 kB (the route and the root's check); the page's chunk ~34 kB, `share.css` 2 kB.

## Built (A1.3b)

Code: `SharedEndpoints.Files` (`RawAsync`: `downloads = download`), `SharedEndpoints.Epub` (`GetPublicShareEpubEntry`,
`ShareOwnBook = "-"`), `EpubEndpoints.ServeEntryAsync` / `CantRead` (shared with the library's route); client
`share-file-source.ts` (`GUEST_FORMATS`, `book`, `readBytes`), `FileSource.book?` (`formats/file-source.ts`, read by
`EpubViewComponent`, also its download link now), `SharedApi.book`, `ShareSession.pass` / `renewed`,
`ShareThumbDirective` (`[sfeShareThumb]="files"`), `ShareViewerComponent.loadFailed`. Tests: `SharedPreviewTests`.

- **Preview whatever the options:** raw without `download` serves every type to guests (the page reads documents by
  `fetch`, which ignores `Content-Disposition`); a type outside `OpensInline` keeps the attachment, the sandbox CSP,
  `nosniff` and `NeverRunByPages`, as the library's raw. Only `download=true` needs `AllowDownload` and the owner's
  `files.download`, and counts. A navigation to raw (no `download`) of a PDF saves it uncounted: not copy protection,
  as videos already were.
- **Formats for guests:** pictures, video, audio, text, prose, Markdown, JSON, CSV, PDF, EPUB; never archives,
  Flash, subtitles (library routes; download only).
- **EPUB:** `shared/{id}/epub/{book}/{**entry}` under the pass cookie's path; `book` is the guest path in base64url
  (`pathToken`), `-` for a share of one file (its path is empty; `.` would be removed by URL resolution). Same
  checks as raw (`Resolve`), `.epub` only, `media` limit and the share's gate, `NeverRunByPagesButStyled`; never
  counted. The reading place is kept under the guest path (`sfe.epub.places`).
- **Pass ending for media:** an `<img>` or player tells no status, so a failure asks `ShareSession.renewed(pass)`:
  the summary is read through `call` (a 404 opens the link again). One check at a time; none for 10 s after one found
  the pass working (thumbnails missing for good don't each read the summary); a file asked with an older pass than
  the current one is just asked again. Each element retries once: the viewer re-creates it (`attempt`, `track item`
  on a copy), a thumbnail sets its `src` again. Texts read by `readBytes` retry once the same way.

## Built (A1.4)

Code: client `app/sharing/` — `ShareCommands` (the `share` item command of `ItemCommands`, group `save` after
Download; `folderEntry` for `FolderMenu`, `searchEntry` for the search's menu and `SearchLinkMenu`), `ShareDialog`
(`share.dialog.ts/.html`, in `ListingDialogsComponent`, `Dialogs.share`; `open(ask)`, `edit(share)`, output `saved`),
`share-form.ts` (`ShareForm`, `formProblem`, `inputOf`, `updateOf`), `share-expiry.ts` (choices, `lastDate`,
`dateProblem`), `ShareLinkComponent` (address, Copy, QR through `shared/qr/qr-code.ts`), `ShareListComponent`
(`scope` `mine` | `space`), `share-status.ts`, `SharesApi` (its own `ApiRequests`), style bundle `styles/sharing.css`
(`LazyStyles` `sharing`). Pages: My account › Share links (`account-section`: "Public links" above "Links to external
players"; the sub-page now also needs `files.share`), Administration › Spaces & accounts › Public links
(`access-section` `shares`, `shares.manage`; help anchor `public-links`). Server: `api/v1/config` `shares`
(`SharesConfig`: `on`, `maxDays`, `requirePassword`, `maxItems`) for a session with `files.share` or `shares.manage`.
Tests: `app/sharing/*.spec.ts`, `PublicShareRouteTests.TheConfigTellsTheShareDialogWhatTheSpaceAllows`, e2e
`share-dialog.spec.ts` (every phone, `@smoke`). Screenshots: `run.mjs` scene `share-page` (`shootOwnerSide`):
`share-dialog.png`, `share-link-ready.png`, `account-public-links.png`, `admin-public-links.png`.

- **Why the config changed:** the owner routes don't say whether the space's links are on nor its limits; the
  dialog must hide "Share…" while off and offer only the ends that `Shares:MaxDays` allows. `on` is the setting and
  not Local mode (as `PublicShareServices.SharesOn`).
- **Hidden / greyed:** "Share…" is hidden without `shares.on`, without `files.share` in the space, in a connection,
  in a search everywhere (`all`), and until the dialog's chunk registered; greyed (`refused`, action `share`) where a
  folder rule takes `files.share` from one of the targets. The folder menu never offers the library's top (the server
  refuses it).
- **What is shared:** one item → `path`; several → `paths` in the listing's order (the selection's order); "Share
  this folder…" → the folder listed; a search or a saved search → `query` + `folder` (the server freezes the results;
  more than `maxItems` is its 400, said in the dialog). The selection is cleared once a link is made.
- **Ends:** 1, 7, 30 days, the space's `maxDays` when not one of them, Never (only without `maxDays`), On a date…
  (23:59 of that day in the browser's time; the last date allowed is the last whose 23:59 is within `maxDays`).
  Proposed: 30 days, or `maxDays` when shorter. Changing a link offers "As it is now" first (nothing sent).
- **Change:** `PATCH` sends title, downloads, folders, new address always; the end and the password only when
  changed; the limit as `downloadLimit` or `noDownloadLimit`. Without "new address" the dialog closes with a toast;
  with it, it shows the new link. The download limit is kept when downloads are turned off (shown only with them).
- **Errors:** 409 `shares-off` and 404 have sentences of their own; a 400's detail is shown as the server wrote it.
  The password is cleared only once the link has it (a refusal keeps it typed).
- **Lists:** keyset pages of 50 ("Show more"); an ended link is updated in place (no reload). "Paused" is the client's
  word for `working` while the current space's `shares.on` is false (other spaces' rows aren't judged: the config
  tells nothing of them). Server administrators get "Show the links of every space" (`allSpaces`). Copy and Change…
  only for the owner; End for both while not ended.
- **Phones:** the dialog is a `sfe-sheet` (a bottom sheet ≤ 640 px); the selection bar's **Share** leaves for its
  "⋯" first, with Download.
- Bundle: first download +2.1 kB (964.2 kB: `share-commands.ts` 1.9 kB, the icon `share`, menu wiring); the dialog
  is in the listing dialogs' chunk, the lists in the administration's, `sharing.css` ~1.5 kB lazy.
- Seams for A1.5: the "off" notices of `share-list.component.html` name the setting `shares.enabled` and the
  Installation page (Local mode): point them at the settings page once it exists; `SharesConfig` is what the settings
  UI changes; the exposure items are still to do.

## Built (A1.5)

Code: client `settings/tabs/sharing-settings.ts` (`SHARE_SETTINGS`, tab `shares`, every field `onlyIn: 'external'`),
page `settingsPage('shares', …, 'shareSettings')` in Spaces & accounts after Public links (`SETTINGS_RIGHTS.shares`
= `shares.manage`; help anchor `public-link-settings`); `ExposureCheck.SharesItems` (`shares-on`,
`shares-without-https`, setting `Sfe:Shares:Enabled`) fed by `SharedSpaces.NamesOnAsync` in `GetExposureAsync`;
`exposure-texts.ts` (`shares-on` links to the settings page, the warning to "Use https only…"). Tests:
`ExposureCheckTests.SpacesWithPublicLinksAreToldAndPlainHttpIsAWarning`, `Sharing/ShareExposureTests`,
`exposure-check.component.spec.ts`, `share-list.component.spec.ts`. Security check: `shares.sh` of
[security-check](../../tools/security-check/README.md). Screenshot: `admin-share-settings.png` (`run.mjs` scene
`share-page`). Docs: Spaces & accounts › Public link settings, Sharing › Turning public links on, the exposure list,
the internet checklist.

- **Where the settings live:** a sub-page of Spaces & accounts beside the list of links (not a tab of Files), since
  the same right (`shares.manage`) sees the links and turns them on; levels and locks as every library setting.
- **Turning on explained** by the tab's intro, the checkbox's hint and its `help` (people without an account, https
  on the internet, what turning off does), not by a confirmation: the docs say the rest.
- **Not done:** "turning them on again says how many come back" (§7): the settings page has no per-key notice; the
  Public links list shows the paused links instead.
- The admin list's "off" notice links to the settings page (it named the key `shares.enabled` before).
- **Exposure** as WebDAV's: External only, spaces read through `TenantRegistry` (running spaces, none while an update
  waits), not in `NothingToFix` (the getting-started item reads no space): no getting-started item either, since
  turning links on is a choice, not a set-up step.

## Built (A3.3: a link to a collection)

Code: `PublicShareKind.Collection`, `PublicShare.CollectionId` (accounts migration `PublicShareCollections`, both
folders; SQLite at start), `Core/Collections/CollectionFiles` (pages, one file, all, by the owner's `PathFilter`),
`CollectionStore.NamesAsync`, `PublicShareTargets.EndCollectionAsync`, `LibraryShareEndings.EndCollectionAsync`;
Api `ShareTargets.CollectionAsync` (`ShareTargetServices`), `SharedGate.CollectionAnswersAsync`,
`SharedScope.ResolveAsync` / `CollectionPlace` / `Collection`, `SharedCollections`, `ShareCollectionNames`,
`SharedArchiveAccess(scope, chosen)`; client `ShareAsk` `collection`, `CollectionHeadComponent` **Share…**
(`[data-collection-link]`), `ShareFolder` cursor (`after`). Tests: `Sharing/SharedCollectionTests`,
`SharedCollectionSecurityTests`, `SharedCollectionUpgradeTests`, `share.dialog.spec.ts`, `share-list.component.spec.ts`,
`share-page.component.spec.ts`, e2e `share-collection.spec.ts`; `security-check/shares.sh` section "Links to a
collection". Screenshot `share-dialog-collection.png` (`run.mjs` scene `share-page`).

- **A kind and a column**, as `Drop`: `Path` stays null, so `PathMoves` and `EndAtOrBelowAsync` never touch these
  rows (a collection id stored as a path would have matched a folder named `12`). Downloads and the end as A1;
  `ShowSubfolders` always false (files only).
- **Read at each request**: the gate reads the collection (`CollectionStore.GetAsync`) and keeps it in the scope; a
  collection gone, or no longer the link owner's (an index rebuilt with ids reused), ends the link `Missing`; deleting
  it through its route ends its links `Deleted`. Pages take the owner's folder rules in SQL (`WhereVisible`, as
  `CollectionReader`), then each file of the page goes through `SharedScope.Place` (view and share now, on the disk,
  outside server files): nothing per request beyond a page (200) and a count (≤ 10 000, the collection's cap).
- **Guest paths are file ids** (`"123"`): stable while the collection changes (positions shift), no folder named.
  Anything else (a path, `id/x`, `-id`, an id of another collection's file) is the one 404. `Resolve` answers null
  for a collection link (only `ResolveAsync` finds its files). Pages: `items?after=` (the cursor `position:fileId`),
  `after` in the answer, `total` on every page.
- **Who shares**: only the collection's owner, private or shared with the space (a shared one is 400 for others, a
  private one 404). The owner's `collections.edit` is not checked at request time: `files.share` and the files' own
  rights are.
- **Zip of the whole collection**: the files the owner may download now (others left out, not refused; a view-only
  link is 403 at once); `Archives.Plan` bounds it (10 000 items, `MaxArchiveMegabytes`); entries by file name, ` (2)`
  for repeats; `SharedArchiveAccess` checks paths against a set of the chosen files (not a scan of a list). Named by
  the title, else the collection's name.
- **Lists**: `collectionName` filled by the Api per page (one query per space of the page through `TenantRegistry`),
  so a rename shows; null when the collection or its space is gone (the client says "A collection that is no longer
  there").
- First download +0.6 kB (954.6 → 955.3 kB: `share-status` names, the head's button wiring).
