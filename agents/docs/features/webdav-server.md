# WebDAV server (the libraries as a network drive)

Status: **F1.1 (read), F1.2 (writes) and F1.3 (locks) built, 2026-12-06**, see [Built (F1.1)](#built-f11),
[Built (F1.2)](#built-f12) and [Built (F1.3)](#built-f13); user docs written (F1.4, E8.1), see [Docs](#docs)
(design: epic step F1.0, 2026-12-06;
[03-protocols-and-sign-in](../development/feature-epic-2026-12/03-protocols-and-sign-in.md)). Threats and their
answers: [webdav-server-security](webdav-server-security.md). Code it will build on: `AccessTokens`,
`AccessTokenAuthentication`, `SignInThrottle`, `CurrentAccess`, `FolderChecks` / `AccessState`
([folder-access](folder-access.md)), `LibraryBrowser`, `LibraryEndpoints.ServeFile`, `FileOperations`, `FileDeletes`,
`FileRenames`, `FileJobs` ([move-and-copy](move-and-copy.md)), `PartialItems` ([partial-files](partial-files.md)),
`Trash` / `PreviousVersions`, `FileContent.OverwriteAsync` ([text-editor](text-editor.md)), `StorageUsageCache`,
`RequestLimits`, `ExposureCheck`, `TenantRegistry`.

SFE answers WebDAV (RFC 4918 class 1 and 2, RFC 4331 quotas) so that Windows Explorer, macOS Finder, Linux file
managers, rclone and phone apps mount a space, with the same accounts, rights, folder rules, trash and versions as the
web app. Clean room: RFC 4918/4331, Microsoft's published WebClient and MS-WDV behaviour, what real clients send;
no code or test suite of Nextcloud, Seafile, Apache or litmus is read or vendored
([clean-room](../development/clean-room.md)).
SFE's own WebDAV *client* ([webdav](webdav.md)) is the first test client.

## 1. Addresses and spaces

- **`/dav/{slug}/{path}`**: one space per prefix, by its slug (unique, fixed once created, already in its links).
  Spaces are separate indexes and roots; a path naming the space keeps every href stable and makes a MOVE between
  spaces visible (refused, §3).
- **`/dav/`** is a read-only collection listing the spaces the caller reaches (a token limited to one space: that
  one). Clients that mount the server's root see folders named by slug; nothing can be written there (403).
- No alias such as `/dav/home/`: two names for one file break hrefs, ETags and `Destination`. The token sheet and
  help pages give the full address of the home folder (`/dav/{slug}/{home}/`) instead (E8).
- **Not under `/api`**: clients write the address by hand, WebDAV has no versions, and `/api`'s guards (the
  `X-SFE-Request` header, the cookie, `TenantMiddleware`) do not fit. The SPA has no `dav` route and its routes stay
  one level deep, so `/dav` never clashes with `MapFallbackToFile`. One endpoint `app.Map("/dav/{**path}")` takes every
  method and dispatches; it is excluded from OpenAPI (`ExcludeFromDescription`, baseline unchanged), carries
  `RightMetadata(files.webdav)` and `.FolderScoped(…)` for the route tests, and `.RequireRateLimiting("dav")`.
- **Virtual directory:** hrefs are `PathBase + /dav/…`. A proxy that strips a prefix without telling makes them
  wrong, so on `/dav` only, `X-Forwarded-Prefix` from a trusted proxy (`TrustedProxies`, `ForwardLimit`) is put in
  front; nothing else (cookie paths) changes. Docs give each proxy's line.
- **Server root:** Windows' WebClient and Office send `OPTIONS /` before using a sub-path. While WebDAV is on in some
  space, `OPTIONS` on any path outside `/dav` that is not a CORS pre-flight (no `Access-Control-Request-Method`)
  answers 200 with `DAV: 1, 2` and `MS-Author-Via: DAV`, nothing else. Office's FrontPage probes (`/_vti_bin/*`,
  `/_vti_inf.html`) answer 404, not the SPA's page.
- **Space resolution:** from the slug, never from a cookie nor `X-SFE-Tenant`. Unknown slug, disabled space, a space
  the account doesn't reach, another space than the token's: the same 404. `CurrentAccess` gets a way to be told the
  space before its first read (as `Reset(guestTenant)`), so `RequireRight`, `FolderChecks` and `FileJobAccess` work
  unchanged; services come from that space's `TenantHost` (`TenantRegistry`), as public shares do.

## 2. Sign-in: access tokens as passwords

- **Basic, password = an access token** (`sfe_…`), user name = the account's sign-in name (case ignored; another name
  counts as a wrong token). `Authorization: Bearer sfe_…` is accepted too (rclone's `bearer_token`, scripts).
- **Never the account's password**: it would skip the second step and turn the account lock into a weapon from any
  mounted drive. **Never cookies**: on `/dav` the policy scheme (`Sfe`) selects a new `DavAuthentication` scheme
  whatever the request carries; a browser's session cookie is ignored, so no page can act through it.
- The token check is shared with `AccessTokenAuthentication` (one `TokenCheck`: parse, throttle per address and
  lookup, `FindAsync`, account re-read, Local mode administrators only, security warning naming `sfe_<lookup>`), so
  wrong passwords count exactly like wrong bearers ([access-tokens](access-tokens.md#throttle-and-logs)).
- 401 carries `WWW-Authenticate: Basic realm="SFE", charset="UTF-8"` (and `Bearer` when one was sent); no body
  but a sentence, no `Set-Cookie`.
- **Second step:** tokens skip it (decision D3 of the 2026-12 audit); `RequireSecondStep` applies to sessions, which
  are the only way to make a token. Said on the help page.
- **Scopes are the token's rights list:** the token sheet gets two presets, "WebDAV, read only" (`library.browse`,
  `files.view`, `files.download`, `files.webdav`) and "WebDAV, read and write" (those plus `files.upload`,
  `files.createFolders`, `files.rename`, `files.move`, `files.copy`, `files.delete`), limited to one space by
  default. After creation the sheet shows the address, the user name and the token as the password. One token per
  device: revoking a lost phone's leaves the others.
- **Windows' WebClient sends Basic only over https** (`BasicAuthLevel` 1 by default). SFE does not offer Digest or
  NTLM (they would need the password); the help page says https, or `BasicAuthLevel` 2 on a home network.
- Rate limits per account (`RequestLimits.Caller`, the token counts as its account): `dav` 16 requests at once,
  queue 500; `dav-listing` (PROPFIND depth 1) 4 at once; `dav-put` 4 at once, queue 32 (as `chunks`).

## 3. Methods

Every request: guards first (§5), then the token, the space, the right `files.webdav`, then the path: decoded once,
each segment checked (no `/`, `\`, NUL, `.`, `..`, empty), `LibraryPaths.TryResolve` → `ToRelative`, `RealPath`
for links and 8.3 names, `FolderChecks` (404 for what isn't seen), `Protected` for reads and `ProtectedFromWrites`
for writes; `.sfe` and names ending `.sfe-partial` / `.sfe-tmp` are 404 to read and 403 to write.

| Method | Does | Rights at the path (folder rules apply) |
|---|---|---|
| `OPTIONS` | `DAV: 1, 2`, `MS-Author-Via: DAV`, `Allow` | authenticated |
| `PROPFIND` | depth 0 or 1, streamed (below) | `library.browse` |
| `GET` / `HEAD` | the file, ranges, ETag; a folder: a short `text/plain` sentence | `files.view` and `files.download` |
| `PUT` | streamed into a partial file, then placed (below) | new: `files.upload` at the folder; over: also `files.delete` at the file |
| `MKCOL` | `FileOperations.CreateFolderAsync`; a body → 415; there → 405; no parent → 409 | `files.createFolders` |
| `DELETE` | `FileDeletes` to the trash (for good when the space always deletes so) | `files.delete` (`files.deletePermanently`), throughout a folder |
| `MOVE` | same folder: `FileRenames`; elsewhere: a move job, waited for | `files.rename` / `files.move` as the web app |
| `COPY` | a copy job (`Depth: infinity` or `0`), waited for | `files.copy` at the target, `files.view` at the source |
| `PROPPATCH` | times only (below) | as writing the file |
| `LOCK` / `UNLOCK` | memory locks, F1.3 (below) | `files.upload` at the folder / the lock's account |
| `POST`, others | 405 | |

- **GET is a download**: a mounted drive copies files out, so `files.download` is needed besides `files.view` (a
  group that may only view in the browser can't mount). Served with `ServeFile`'s protections: `FilePolicy` sandbox
  CSP, `nosniff`, safe types, `Content-Disposition: attachment` outside media, so a file opened in a browser at its
  `/dav` address never runs on the app's origin. Strong ETag `"<size hex>-<mtime ticks hex>"`, `Last-Modified`,
  `If-Range`, `If-None-Match`; no `no-store` on pictures (clients cache by ETag).
- **PROPFIND:** a body up to 64 KB (`allprop`, `propname`, `prop` with at most 100 names; empty = `allprop`).
  `Depth: infinity` → 403 with `<propfind-finite-depth/>`; **no Depth header counts as 1** (RFC says infinity; every
  client tested lists folders with 1). Depth 1 enumerates the disk (`EnumerateFileSystemInfos`, `LibraryBrowser.ToItem`
  for each entry) and writes each `<response>` as it comes with an async `XmlWriter`, flushing every 200: memory stays
  flat for a folder of a million entries, nothing is sorted, nothing read from the index (it may lag the disk). The
  status line is sent before the body: an error halfway ends the document cleanly with what was written. Folder
  rules: `ListingFilterOf` (hidden names left out; a path-only folder lists only its `Only` children, no
  enumeration). **No paging:** no client implements one; huge folders are bounded by streaming and `dav-listing`.
- Properties: `resourcetype`, `getcontentlength`, `getlastmodified`, `creationdate`, `getetag`, `getcontenttype`
  (by extension), `displayname`, `supportedlock` and `lockdiscovery` (F1.3), `quota-available-bytes` and
  `quota-used-bytes` (asked by name only, on folders: the volume from `StorageUsageCache`, free minus
  `Files:MinimumFreeSpaceMegabytes`; in a home folder with a storage limit, its use and room: [quotas](quotas.md)), `Win32FileAttributes` (hidden and
  read-only bits from the disk). Unknown names: a 404 `propstat`. Short prefixes (`d:`) and only what was asked: the
  WebClient refuses answers over `FileAttributesLimitInBytes` (1 MB by default).
- **Listed:** hidden items always (sync tools must see what they wrote; .NET marks every dot-file hidden on Linux;
  hiding is not protection, folder rules are), whatever `Sfe:ShowHiddenItems` says. Never listed: `.sfe`, partial
  and `.sfe-tmp` items, Finder's files while they are discarded (§4).
- **PUT:** `Content-Length`, or chunked (Finder; `X-Expected-Entity-Length` read when sent). Refused before reading:
  over `Files:Uploads:MaxFileSizeMegabytes` (413), more than the volume can take above the free-space margin (507),
  a name `FileNames.Check` refuses or the index can't hold (`IndexPathLength`, 403). Kestrel's body limit lifted for
  this endpoint (`IHttpMaxRequestBodySizeFeature`); `MinRequestBodyDataRate` kept. The body goes to a free
  `name.sfe-partial` in the target folder (`CreateNew`, 1 MB buffers, `ItemsBeingWritten` so web tabs show its
  progress, free space checked as it grows: 507 and the partial removed); a cut-off request removes it. Then:
  - new name: renamed into place, indexed at once (`IndexFilesAsync`), `Invalidate` (change feed), 201;
  - over a file: the old content leaves for the trash as a **previous version** (moved, not copied: the new content
    is complete), the partial takes the name, the index row is refreshed so tags, ratings and favourites stay, 204.
    One version per token and file per 15 minutes (later saves in the window replace the content without a new
    version) and none of an empty file (Windows sends a `PUT` of 0 bytes before the content). A space that always
    deletes for good keeps none and needs `files.deletePermanently`;
  - `If-Match` (ETag) and `If-None-Match: *` → 412 when not met; a folder there → 405;
  - `X-OC-MTime` (seconds, sent by rclone and sync apps) sets the date and is answered `X-OC-MTime: accepted`.
  Concurrent PUTs of one name: the last to finish wins, the other's content becomes a version.
- **MOVE / COPY:** `Destination` must name this host and port (scheme ignored: proxies end TLS; another host: 502),
  `/dav/{same slug}/` (another space: 502), go through the path checks above, not into the source itself (403).
  `Overwrite: F` (or a clash the caller may not replace) → 412; `T` (default) replaces: the item there goes to the trash
  first, a folder whole (RFC 4918: delete then move; never a merge). A move or copy elsewhere starts a `FileJobs` job
  with the conflict choice set (never `Ask`), the `JobToken`, and a new **`NewName`** for a single item (jobs keep names
  today); the request awaits `FileJobs.Completion` and answers 201/204, or 207 naming the items left out. Cut off by the
  client, the job goes on and shows in the account's operations panel. A folder move that would let someone gain access
  (`CompareMoveAsync`) is refused (403, the sentence says to move it in the web app, which asks): WebDAV can't confirm,
  and access is never widened silently.
- **Save by rename** (gedit and LibreOffice through GVfs, davfs2): a MOVE of a file over a file of the same folder
  with `Overwrite: T` keeps the target's index row and tags and makes its old content a previous version, as a PUT
  over it would; otherwise each save would drop the tags.
- **PROPPATCH:** body up to 64 KB, 50 properties. `getlastmodified` and `Win32LastModifiedTime` set the date (a
  deliberate exception: RFC calls `getlastmodified` protected, but sync apps set it), `Win32CreationTime` the
  creation date where the system has one; `Win32LastAccessTime` and `Win32FileAttributes` are answered 200 and
  ignored (Explorer reports a failed copy otherwise). Any other property: 403 in its `propstat` (no dead properties:
  nothing stored).

## 4. Locks (F1.3)

- Class 2 in memory, per space (`DavLocks`, a singleton of the space's container): token `urn:uuid:…`, path, depth
  0 or infinity, exclusive or shared, owner XML kept as text up to 1 KB, account, token id, expiry. A restart
  forgets them (clients lock again); nothing goes to a database.
- Timeout: what the client asks, at most `WebDav:LockMinutes` (60); `Infinite` gets that maximum. Refreshed by a
  `LOCK` with `If` and no body. Expired locks are dropped when met and by a sweep each minute.
- Caps: 1 000 locks per account, 10 000 per space (503 and a warning beyond). A depth-infinity lock on a folder
  checks the space's locks below it: O(locks), bounded by the cap.
- Checked on every WebDAV write (PUT, DELETE, MOVE at source and destination, COPY's destination, MKCOL, PROPPATCH):
  a lock of the path or a depth-infinity lock above needs its token in `If` from the same account, else 423 with
  `<lock-token-submitted/>`. A DELETE or MOVE of a folder also meets locks below it.
- **The web app and jobs ignore WebDAV locks** (advisory for them, as the RFC allows): the file stays changeable in
  the browser; listing locks in the web app is left for later.
- `LOCK` on a name not there creates an empty file (RFC 4918 §9.10.4: Office and Windows do it before `PUT`);
  `UNLOCK` only by the lock's account (another: 403; a space administrator's own "unlock" is left for later).
- `If` header: parsed with a bounded grammar (8 KB, 20 lists, `Not`, lock tokens and ETags); unparseable → 400.

## 5. Rules kept, settings, modes

- **Guards** as `RequestGuard` for `/api`: 503 while an update waits or before the setup; a Local server answers its
  own computer only (`LocalVisitor.IsOnThisComputer`) and administrators' tokens only (the shared token check);
  `SecondStepGuard` and `PasswordChangeGuard` don't apply (no session).
- **Rights and folder rules** on every request through `CurrentAccess` (account now ∩ token's list), so a right lost,
  a rule added, an account disabled or a token revoked stops the next request. `Sfe:Rights:Disabled`, the space's
  **Files read-only** switch and `LinksOutsideLibrary: ReadOnly` refuse writes (403) as in the web app.
- **New right `files.webdav`** ("Use the space as a network drive"): space scope, `Kind = Read`, `AtFolder` null,
  not `GuestAllowed`, default groups Administrators and Users, `since` Revision + 1 (open question 1). Without it an
  administrator could not keep a group off mounted drives except by switching the whole space off.
- **Setting `WebDav:Enabled`**: library level, server default **false** (server level for the default and a lock,
  [settings-levels](settings-levels.md)); off, every `/dav` path of that space is 404 and `/dav/` doesn't list it.
  Needs access tokens on (`Security:AccessTokens:Enabled`): the settings page says so. Both modes (Local: this
  computer only).
- Also `WebDav:MacMetadata` (library: `Discard` by default, or `Keep`; open question 3) and `WebDav:LockMinutes`
  (server, 60, 1 to 1440).
- **Finder's files** (`._name`, `.DS_Store`): with `Discard`, a PUT answers 201 and writes nothing, PROPFIND and GET
  don't find them, DELETE answers 204; the library holds no AppleDouble clutter. Finder tags and resource forks are
  lost (said in the docs). `Keep`: written as any file.
- **Index and web tabs** stay current: every write goes through the services above, which index at once and call
  `LibraryBrowser.Invalidate` (change feed `changed`, origin null; the watcher's own-change window keeps it told once).
- **Scans:** a write meeting `ScanCoordinator.TryBeginOperation`'s refusal waits up to 30 s for the scan, then 503
  with `Retry-After: 60` (most clients retry; Explorer shows an error).
- **Undo:** none for WebDAV changes (the web app's undo is per tab); the trash and previous versions are the way back.
- **Exposure check:** `webdav-on` (notice: spaces with WebDAV on), `webdav-without-https` (warning: on while
  `RequireHttps` is false: Basic carries the token in clear). The internet checklist and the proxy blocks
  ([proxy-check](../../tools/proxy-check/README.md)) gain WebDAV lines: no body size limit, request buffering off,
  every method passed, `X-Forwarded-Prefix` when stripping a prefix.
- **Logs:** writes at information as `AccessTokenAudit` does for bearers ("PUT /dav/home/Photos/a.jpg answered 201 to
  ann through access token 7 “Phone”"); PROPPATCH, LOCK, UNLOCK at debug; refusals as security warnings with the
  lookup only. `AccessTokenAudit` is extended to the Basic scheme. The token's `LastUsed` / `LastUsedFrom` show
  which device mounts.

## 6. Clients and their needs

| Client | Needs | Test |
|---|---|---|
| Windows Explorer (WebClient) | https for Basic; `OPTIONS /`; answers under 1 MB (`FileAttributesLimitInBytes`); files over 50 MB need `FileSizeLimitInBytes` raised; `Win32*` PROPPATCH 200; LOCK before Office saves | by hand on this machine: `net use Z: https://…/dav/<slug>/ /user:<name> <token>`, copy in and out, a 60 MB file, rename, delete; recorded sequences as tests |
| Office (Windows, macOS) | `MS-Author-Via`, LOCK/UNLOCK, lock-null create, `If` with lock tokens; `/_vti_bin` 404 | by hand: open, save, save as; F1.3 |
| macOS Finder | `DAV: 1, 2` for read-write (read-only otherwise); chunked PUT; `._*` / `.DS_Store`; quota props; names in NFD (kept as sent: tested, not normalised) | by hand (owner's Mac, or a recorded sequence) |
| GNOME (GVfs `davs://`), KDE (KIO), davfs2 | depth 1, ETags, save by rename (MOVE over), davfs2's locks and `If-Match` | WSL: `davfs2` mount and `gio` copy in the check tool |
| rclone | depth 1, `getlastmodified`, `X-OC-MTime` (vendor `owncloud`) or none (`other`), MOVE/COPY | Docker, in `webdav-check`: `lsjson`, `copy`, `sync`, `check` both ways |
| Infuse, VLC, nPlayer | GET with ranges, `getcontentlength`, depth 1 | `curl` range checks; real phones by hand (F1.4) |
| KOReader | GET, PUT (statistics and progress files), MKCOL | recorded sequence |
| FolderSync, PhotoSync, Möbius Sync (E8) | MKCOL on the way, PUT, PROPFIND to skip what is there, dates by `getlastmodified` or PROPPATCH | by hand (E8.1); PhotoSync's PUT/MKCOL sequence as a test |

"Recorded sequences" are SFE's own captures of what a real client sent (method, headers, body), kept as test
fixtures and replayed against the test server: behaviour, not anyone's code.

## 7. Steps (one session each)

- **F1.1 Read-only and the foundations:** setting, right, `DavAuthentication` (Basic and Bearer) and the shared token
  check, `/dav` in the scheme selector, guards, slug and path resolution, hrefs (`PathBase`, `X-Forwarded-Prefix`),
  `CurrentAccess` told the space, OPTIONS (also `/`), PROPFIND depth 0/1 streamed (spaces, folders, files, quota),
  GET/HEAD, rate limits, refusal logs, exposure items, the token sheet's presets and address. Tests: auth matrix
  (wrong, revoked, other space, disabled account, Local mode, a cookie alone gets 401), folder-rule matrix (hidden,
  path-only, read-only), the traversal list of security.md through `/dav`, XML bodies (DTD, entities, depth, size),
  a folder of 20 000 entries streamed with memory flat, ranges and ETags, `FileStoreContract`'s reads through SFE's
  own `WebDavProvider` pointed at the test server, `webdav-check` gains `--sfe`: rclone `lsjson`/`copy` from a
  running SFE.
- **F1.2 Writes:** PUT (partial, chunked, limits, versions, `If-Match`, `X-OC-MTime`), MKCOL, DELETE, MOVE/COPY
  (renames, jobs with `NewName` awaited, `Overwrite`, refused gains, save by rename), PROPPATCH, Finder's files,
  scan waits, audit lines. Tests: the whole `FileStoreContract` through `WebDavProvider`, RFC checks written from RFC
  4918 (status per case: MKCOL over a file, without parent, with a body; COPY/MOVE onto itself, into itself,
  `Overwrite: F`; DELETE of a missing name; unknown properties), tags and favourites kept over a PUT and a save by
  rename, versions and their window, trash and restore, change feed events, folder rules on every write, rclone
  `sync` + `check` round trip.
- **F1.3 Locks and client quirks:** `DavLocks`, `If`, lock-null, caps and sweep, `DAV: 1, 2`. Tests: lock, refresh,
  expiry, shared vs exclusive, 423 without the token, another account's token, depth infinity above and below, caps;
  recorded sequences of Windows, Finder, Office, davfs2 and KOReader replayed; `net use` and davfs2 by hand.
- **F1.4 Docs and help pages:** `docs/user-guide/network-drive.md` per client (Windows: https, the 50 MB and 1 MB
  limits, `BasicAuthLevel`; macOS; Linux; rclone; Infuse, VLC, nPlayer, KOReader, FolderSync, PhotoSync) with
  screenshots; administration page (setting, right, proxies); proxy-check configurations with WebDAV and the check
  run; the next security audit's line. E8.1 follows on these pages.

## 8. Open questions for the owner

1. Who gets `files.webdav`? **Recommended:** Administrators and Users by default (the space's switch, off, is the
   deliberate step); Guests never.
2. Accept the account's password instead of a token for accounts without a second step? **Recommended:** no, tokens
   only (one per device, revocable, its own throttle, no account lock from a drive with an old password).
3. Finder's `._*` and `.DS_Store`: **recommended** `Discard` by default (a clean library for every other client);
   `Keep` for households that want Finder tags. To confirm with a real Mac in F1.3: if Finder fails on a discarded
   `._` file, they are kept in memory for the session instead.
4. Hidden items through WebDAV: **recommended** always listed (sync apps loop otherwise), whatever
   `Sfe:ShowHiddenItems` says for the web app.
5. A folder moved through WebDAV into a place where others would see it: **recommended** refused (do it in the web
   app, which asks); alternatives were moving with pinned access (`keepAccess`, silent new rules) or moving anyway.

**Answered by the owner (2026-12-06):** `files.webdav` for **Administrators only** by default (others get it from an
administrator); access tokens only, never the account password; Finder's `._*` and `.DS_Store` discarded by default
(`WebDav:MacMetadata`), hidden items always listed over WebDAV; a folder move that would give others access is
**allowed** (logged as a security line, as the web app's confirmed move is), not refused — this replaces the note's
recommendation where it differs.

## Built (F1.1)

Code: `Sfe.Api/Endpoints/WebDav/` (`DavEndpoints` + `.Propfind`, `DavTarget`, `DavSpaces`, `DavSpace`, `DavPlaces`,
`DavListing`, `DavMultiStatus`, `DavProperties`, `DavBodies`, `DavFiles`, `DavQuotas`, `DavHrefs`, `DavPeer`,
`DavServerRoot`, `DavAnswers`); `Security/BearerAccess/` `DavAuthentication`, `TokenCheck` (shared with
`AccessTokenAuthentication`), `TokenAttempt`; `Security/RateLimits/DavLimits`; `CurrentAccess.UseSpace`; Core
`WebDavRights` (since 22), `WebDavOptions`, `WebDavSettings`; client: setting `webDav.enabled` (File management ›
Network drive), token sheet's "What it is for" (`token-parts.ts` `rightsForUse`, `webDavAddress`), exposure texts.
Tests: `tests/Sfe.Tests/NetworkDrive/` (base `DavTestBase`, `DavWorld`).

- **Right** `files.webdav`: Administrators only (owner), space scope, `Read`, no folder level (checked with
  `state.Has`, the paths with `library.browse` / `files.view` + `files.download`). Without it in a space the caller
  reaches: 403 with a sentence and a security warning; unknown, off, disabled, unreached or another space than the
  token's: the same 404.
- **Pipeline:** the selector (`SchemeOf`) gives `/dav` to `DavAuthentication` whatever the request carries (cookies
  never read). `RequestGuard` applies its migration, setup and Local checks to `/dav` (Local from another computer:
  403 problem), then lets the route answer its own 401 (`Basic realm="SFE", charset="UTF-8"`, plus `Bearer` when
  one was sent). `SecondStepGuard` / `PasswordChangeGuard` only look at `/api/v1`, `TenantMiddleware` only at `/api`:
  nothing to change. `SecurityHeaders`: CORP `same-origin`, `X-Robots-Tag`, `private, no-cache` when the route set
  none. `AccessTokenAudit` now skips PROPFIND too (it logs Basic requests like bearers: writes, from F1.2).
- **Route:** `app.Map("/dav/{**path}")` (matches `/dav` too), `AllowAnonymous` + `RightMetadata(files.webdav)` +
  `FolderScoped` + `RequireRateLimiting("dav")` + `NeverRunByPages` + `ExcludeFromDescription`; listed in
  `AnonymousRouteTests`. Order in the handler: token (401) → address (400) → method (405 for anything but OPTIONS,
  PROPFIND, GET, HEAD: `Allow` says so) → `/dav/` or the space → right → OPTIONS → path → PROPFIND / GET.
- **Address** (`DavTarget`): read from `IHttpRequestFeature.RawTarget` (the request line as sent; `PathBase`'s
  segments skipped), each segment decoded once; empty, `.`, `..`, or holding `/`, `\`, NUL: 400. Fallback when there
  is no raw target: `PathBase + Path` re-encoded. HttpClient removes dot segments (even `%2e%2e`) before sending and
  ASP.NET refuses `%00` itself, so those cases are unit tests on a `DefaultHttpContext` (`DavTargetTests`).
- **Space** (`DavSpaces.OpenAsync`): slug (case ignored) → running host (`TenantRegistry`) with `WebDav.Enabled` →
  `CurrentAccess.UseSpace(id)` → state must be of that space. Services come from the host, not the request
  (`TenantMiddleware` is never run for `/dav`). `/dav/` lists, per space, reached ∩ token's space ∩ on ∩
  `files.webdav` (rights evaluated directly, not through `CurrentAccess`); displayname = slug.
- **Places** (`DavPlaces.Find`): no segment ending `.sfe-partial` / `.sfe-tmp`, `TryResolve`, exists, not
  `FileEndpoints.Protected` (server files, work folder where links lead), `state.At` (both spellings and the real
  path): a folder needs `IsVisible` (path-only counts), a file `library.browse`. Anything else 404.
- **PROPFIND:** `Depth` missing = 1, `infinity` 403 `propfind-finite-depth`, other values 400; body read whole up to
  64 KB (413), parsed with no DTD / resolver / entities, depth ≤ 16, ≤ 100 names (400). Modes `allprop` (with
  `include`), `propname`, `prop`. `DavMultiStatus` writes with a **synchronous `XmlWriter` into a buffer sent with
  `WriteAsync` every 200 items** (not an async `XmlWriter`: one sync call on the response body would throw under
  Kestrel; this keeps it simple and as flat); 207 and headers are sent first, an IO error halfway closes the document
  and is logged. Listing (`DavListing`): `EnumerateFileSystemInfos` with nothing skipped (hidden items listed),
  `ListingFilterOf` via `BrowseEndpoints.FolderListing`, `ToItem` to drop the work folder; a path-only folder looks up
  only its `Only` names. Names XML can't hold become U+FFFD in `displayname` (hrefs are percent-encoded).
- **Listings at once:** `dav-listing` is a `ShareGates` key per caller (`DavLimits.ListingKey`, 4 places, 60 s wait,
  then 503 `Retry-After: 30`): one route serves every method, so it can't be a rate-limit policy.
- **Properties** (`DavProperties`): `displayname`, `resourcetype`, `getcontentlength`, `getlastmodified` (RFC 1123),
  `creationdate`, `getetag` (`"<size hex>-<ticks hex>"`, files), `getcontenttype` (`LibraryEndpoints.ContentTypeOf`);
  by name only: quotas (folders; read once per request for the folder asked, `StorageUsageCache` key shared with the
  storage bar), `Win32FileAttributes` (hidden, read-only bits), `Win32CreationTime`, `Win32LastModifiedTime`.
  Others: 404 `propstat`. Prefixes `d:` and `z:`.
- **GET/HEAD** (`DavFiles`): `TypedResults.PhysicalFile` with ranges, `If-None-Match`, `If-Range`, strong ETag,
  `FilePolicy` CSP, attachment outside `OpensInline` types; no `no-store` (not `ServeFile`, which sets it on
  pictures). A folder: 200 with a sentence. Needs `files.view` and `files.download` at the file (403 otherwise).
- **Hrefs** (`DavHrefs`): `X-Forwarded-Prefix` + `PathBase` + `/dav/…`, each name `Uri.EscapeDataString`d. The
  prefix counts only when `DavPeer` (a middleware **before** `UseForwardedHeaders`, so it still sees the proxy's
  address) found the connection's peer among `ForwardedHeadersOptions.KnownProxies` / `KnownIPNetworks` (loopback by
  default); a prefix that isn't a plain path or climbs is ignored.
- **Server root** (`DavServerRoot`, after `UseStatusCodePages`): `/_vti_bin…` and `/_vti_inf.html` always 404;
  `OPTIONS` outside `/dav` **and `/api`** (bent from the design: API OPTIONS keep their answers) without
  `Access-Control-Request-Method` answers 200 with `DAV`, `MS-Author-Via`, `Allow` while some space has WebDAV on
  (`DavSpaces.NamesOnAsync`, never while the install waits for its update: starting a space updates its index).
- **Exposure:** `webdav-on` (notice, the spaces' names) and `webdav-without-https` (warning, links to "Use https
  only…") from `ExposureCheck.WebDavItems`, External only, added by `GetExposureAsync`. Not in `NothingToFix` (the
  getting-started item reads no space).
- **Token sheet:** "What it is for" (shown with `files.webdav`): a program, or a network drive that reads / reads and
  changes files; a drive fills the rights (those the session holds) and the current space; after creation the sheet
  shows the address (`dav/<slug>/` under `document.baseURI`, `dav/` for every space), the user name and "the token
  above" as the password.
- Seams for F1.2: `DavAnswers.Allowed` / `Classes`, `DavEndpoints.IsRead` (the 405), `DavPlaces.IsBeingWritten`,
  `DavSpace.Services` (the space's `FileOperations`, `FileJobs`…), `DavBodies.ReadAsync` (PROPPATCH's 64 KB),
  `DavLimits` (add `dav-put`), the audit (PROPPATCH at debug). F1.3: `Classes` to `1, 2`, `DavProperties` gets
  `supportedlock` / `lockdiscovery`. Kestrel's body limit is still the default (30 MB): F1.2 lifts it for PUT.
- Live check: `agents/tools/webdav-check/sfe.sh` runs rclone (Docker) against a running SFE: `lsjson -R`, `cat`,
  `copy`, the account's password refused ([README](../../tools/webdav-check/README.md)). A separate script rather
  than `run.sh --sfe`: it builds and starts SFE itself and needs no certificate.

## Built (F1.2)

Code: `Sfe.Api/Endpoints/WebDav/` `DavWrites` (dispatch: the space's top 403 / MKCOL 405, Finder's files),
`DavRequest`, `DavSlot` (where a write goes), `DavRights`, `DavPut`, `DavMkcol`, `DavDelete`, `DavTransfers`
(+ `.Jobs`), `DavDestination`, `DavProppatch` + `DavPatchBodies`/`DavPatch`, `DavConditions`, `DavScans`,
`DavVersionWindows`, `DavMacFiles`, `DavMethods`; Core `Files/StreamedWrites/` (`StreamedFiles` begin + write,
`StreamedPlacing`, `RenameSaves`, `StreamedFile`, `StreamedPlace`, `StreamedStatus`), `Files/Writing/ContentSwaps`
(shared with `FileContent`: copy or move the old content in as a version, swap, refresh the row), `Trash`
`MoveVersionInAsync` / `TakeBackVersionAsync`, `FileJobs.RunAsync`, `FileJobRequest.NewName`, `WebDavOptions.MacMetadata`
(setting `webDav.macMetadata`, `discard` / `keep`). Tests: `NetworkDrive/` `DavPutTests`, `DavChangeTests`,
`DavRfcTests`, `DavWaitTests` (base `DavWriteTestBase`); `Sfe.Client.Tests` `SfeDriveStoreTests` (the whole
`FileStoreContract` through `WebDavProvider` against the same test server's `/dav/{slug}/Store/`); `sfe.sh` sync
and check.

- **Order of a write:** the dispatcher (after the token, space, right, OPTIONS) → `DavSlot.Find` (parent seen and a
  folder, else 409; `writable` false for a name being written, `ProtectedFromWrites` parent or item → 403; a name
  taken by something the caller doesn't see → 403) → rights → method. Rights: PUT `files.upload` at the folder, over
  a file also the delete right (`DavRights.DeleteRight`: `files.deletePermanently` when the space always deletes so)
  at the file and folder; MKCOL `files.createFolders`; DELETE the delete right at item, parent and throughout;
  MOVE in place `files.rename` throughout, elsewhere `files.move` throughout + at the target folder; COPY
  `files.view` at the item + `files.copy` at the target folder (jobs check again per item); PROPPATCH `files.upload`
  at the item. Refusals: `DavRights.RefuseAsync` (403 sentence + security warning).
- **PUT:** `Content-Range` 400; conditions (`DavConditions`, weak compare, `*`) before the body; `dav-put`
  (`ShareGates`, 4 per caller, waits 2 min, then 503: not a queue of 32 as designed); then Kestrel's body limit
  lifted (`IHttpMaxRequestBodySizeFeature`). `StreamedFiles.BeginAsync` refuses before reading: folder (409), name
  (`NewNameChecks`, 403), a folder there (405), index path length, `MaxFileSizeMegabytes` from `Content-Length` or
  `X-Expected-Entity-Length` (413), free space minus `MinimumFreeSpaceMegabytes` (507); writes `name.sfe-partial`
  (`PartialItems.FreeName`, `CreateNew`, `ItemsBeingWritten` so tabs show it) with 1 MB pooled buffers, size and free
  space checked again every 64 MB; disposing an unplaced `StreamedFile` deletes the partial (a client gone, a
  refusal). `StreamedPlacing` under the scan gate (retried 30 s by `DavScans`, then 503 `Retry-After: 60`): new →
  `File.Move` + `IndexFilesAsync` (201); over → `ContentSwaps.PutInPlaceAsync` (204): with a version, the old file is
  **moved** into the trash (`MoveVersionInAsync`) then the partial renamed in (failure: moved back); without, a
  `File.Replace`. The row is refreshed (`RefreshFileAsync`), so tags, rating, favourites stay. A link or read-only
  file there 403. A file appearing meanwhile without the delete right: 412.
- **Versions:** none when the space deletes for good, none of an empty file, one per (space, token, path lower-cased)
  per 15 minutes (`DavVersionWindows`, root singleton, memory, swept past 10 000 keys). `X-OC-MTime` (seconds) sets
  the date after placing and answers `X-OC-MTime: accepted`; the new ETag is sent.
- **MOVE / COPY:** `DavDestination`: absolute URL (host and port compared, scheme not; IPv6 brackets) or a path, must
  start with `DavHrefs.Root` (proxy prefix included), segments decoded once (`DavTarget.Below`), same slug: else 502
  (other host, space, or outside `/dav`) / 400 (unreadable, `..`, encoded `/`). Onto itself / into itself 403;
  `Overwrite` T/F else 400; COPY `Depth` 0/infinity else 400 (0 on a folder = a new empty folder). Rights checked
  **before** anything at the destination is removed. Destination taken: F → 412; T → save by rename when MOVE of a
  file over a file in the same folder (`RenameSaves`: `PutInPlaceAsync` then the source's row forgotten; target
  keeps row and tags, old content a version, 204), else the item there to the trash (`DavDelete.RemoveAsync`) and
  204 at the end. In place → `FileRenames`. Elsewhere → `FileJobs.RunAsync` (Start + await `Completion`; a client
  gone stops the wait, not the job) with `ConflictChoice.Skip` (never Ask: a name taken meanwhile → 412), `KeepTags`,
  `NewName`, the `FileJobAccess` of the token. One item's result → status (no 207 for items a folder copy left out:
  later if a client needs it).
- **Widening folder move:** allowed (owner), `CompareMoveAsync` gains logged as a security warning ("…which gives more
  access to N groups or accounts").
- **`FileJobRequest.NewName`** (`[JsonIgnore]`: never from the API, OpenAPI unchanged): only for one item, checked by
  `NewNameChecks` in `FileTransfers.NameOf` (Invalid otherwise); `JobItem.KeepsItsPlace` replaces the "same folder"
  tests (a copy in its own folder under another name no longer keeps both; a move with another name isn't skipped).
- **PROPPATCH:** body ≤ 64 KB, ≤ 50 properties, `DavBodies.ReaderSettings`; `getlastmodified` /
  `Win32LastModifiedTime` (RFC 1123 or ISO) → write time, `Win32CreationTime` → creation; `Win32LastAccessTime`,
  `Win32FileAttributes` and removing a known one → 200 ignored; unreadable date 409, others 403, then nothing done
  and the rest 424. Row refreshed for a file, listing invalidated. Audit line at debug (`AccessTokenAudit`).
- **Finder's files** (`._*`, `.DS_Store`) with `Discard`: `DavPlaces.Find` and the listing skip them; PUT drains the
  body (Kestrel's default limit kept) and answers 201, DELETE 204, others 404.
- **Answers:** `DavAnswers.Allowed` lists every write method; `DAV: 1` still (F1.3). The root `/dav/` refuses writes
  (403).
- Seams for F1.3: `DavWrites.HandleAsync` (put the lock check before the dispatch, `If` header), `DavSlot` (a lock-null
  PUT/LOCK target), `DavAnswers.Classes`, `DavMethods` (LOCK/UNLOCK), `AccessTokenAudit.IsDetail` (LOCK, UNLOCK).
- Not done: the 50 MB Windows limit by hand, a 207 listing items a folder copy left out, the scan-wait 503 through
  HTTP (only `DavScans` in a unit test).

## Built (F1.3)

Code: `Sfe.Api/Endpoints/WebDav/` `DavLocks` (root singleton, a `DavSpaceLocks` table per space id), `DavLock`
(+ `DavLockScope`, `DavLockHolder`), `DavLockPaths`, `DavLockCaps`, `DavLockTaking`, `DavLockMethod` (LOCK),
`DavLockRefresh`, `DavLockTarget`, `DavLockNull`, `DavLockTimeouts`, `DavLockInfo` (the body), `DavUnlock`,
`DavIfHeader` (+ `DavIfList`, `DavIfCondition`), `DavLockCheck` + `DavLockState` (every write), `DavLockXml`,
`DavLockView` + `DavQuestionFor` (PROPFIND); Core `WebDavOptions.LockMinutes` (setting `webDav.lockMinutes`,
server level, 1–1440). Tests: `NetworkDrive/` `DavLockTests`, `DavLockPartsTests`, `DavClientSequenceTests`,
`DavRecordedTests` (base `DavLockTestBase`); recordings in `tests/samples/webdav-recordings/`; `sfe.sh --davfs2
--record <folder>` ([README](../../tools/webdav-check/README.md)).

- **Order in `DavWrites.HandleAsync`:** the space's top (LOCK and UNLOCK there 403: one client would hold the whole
  space) → LOCK / UNLOCK → Finder's discarded files → `DavLockCheck` → the method → after a 2xx DELETE or MOVE, the
  source's locks (and those below) are dropped (`ForgetAt`): locks belong to addresses (RFC 4918 §7.7), so a lock on
  a MOVE's or a save by rename's destination stays.
- **`If`** (`DavIfHeader`): untagged lists or tagged ones, `Not`, `<token>` and `[etag]` (`W/` kept), 8 KB, 20 lists of
  20 conditions; unreadable 400. A list holds when every condition holds for its resource (a tag is resolved as a
  `Destination` is: `DavDestination.Resolve`; another host or space holds nothing); a token holds when it is one of
  the locks **covering** the resource (its own and depth-infinity ones above), an ETag by weak comparison. The header
  holds when any list does, else 412. `DAV:no-lock` never matches.
- **Submitted tokens:** every non-negated token of the header whose lock is held by the request's **account** (any of
  its access tokens: two devices of one person share locks). Another account's token counts for nothing (423).
- **What needs a token:** PUT over a file and PROPPATCH: the locks covering it; a new item (PUT, MKCOL, COPY/MOVE
  destination): those and a depth-0 lock of its folder; DELETE, MOVE's source, a replaced destination: also every lock
  below. COPY's source needs none. 423 body `lock-token-submitted` with the lock root's href.
- **LOCK:** `Depth` 0 or infinity (missing = infinity; a file's lock is depth 0 whatever is asked; 1 → 400); body ≤
  16 KB, read with `DavBodies.ReaderSettings`, depth ≤ 16 checked in a first pass, `lockscope` + `locktype write` (else
  400); owner kept as its inner XML (`ReadInnerXml`, which adds the namespace declarations it needs, so it is written
  back raw) up to 1 KB, else its text cut to 1 KB and escaped. Needs `files.upload` at the item (a folder's own
  access, a file's) or, for a new name, at its folder (403 otherwise; 409 without the folder). Conflict: any exclusive
  lock among those covering the path (and, for depth infinity, below it), or any lock when exclusive → 423
  `no-conflicting-lock`. Caps (`DavLockCaps.Usual`: 1 000 per account and space, 10 000 per space) → 503 with
  `Retry-After` and a security warning. Answer 200 (201 when it made the file), `Lock-Token`, `prop/lockdiscovery`.
- **Lock-null:** the empty file goes through `StreamedFiles` / `StreamedPlacing` (indexed, change feed) after the
  lock is taken; a refusal removes the lock again. Finder's discarded files are locked with nothing on the disk (Finder
  locks its `._` files too), and UNLOCK them as usual.
- **Refresh:** LOCK without a body: the `If` header must name a lock of the account covering the address (else 412;
  no `If` 400); new timeout from `Timeout`.
- **Timeout** (`DavLockTimeouts`): the first readable value of `Timeout` (`Second-n`, `Infinite`), clamped to 1 s …
  `WebDav:LockMinutes`; none or `Infinite` → that longest. Read from the space's options: a server key
  (`SettingCatalog.ServerKeys`), so every space has the server's value.
- **UNLOCK:** `Lock-Token: <…>` (else 400); unknown, expired or not covering the address → 409
  `lock-token-matches-request-uri`; another account → 403 + security warning (decided: **not even administrators**;
  the lock ends with its timeout, 60 minutes at most); else 204.
- **Memory:** `DavSpaceLocks` keeps locks by token and by path (`LibraryPaths.PathComparer`), counts per account; one
  `Lock` per space. Expired locks are dropped when a call meets them, and `DavLocks` sweeps all at most once a minute
  on the next call (no timer: without requests nothing grows). Empty tables stay (removing one while a request adds to
  it would lose a lock). Paths are the request's segments joined, not `DavPlace.Relative`.
- **PROPFIND:** `supportedlock` (exclusive, shared) and `lockdiscovery` (each covering lock: type, scope, depth,
  owner, `Second-n` left, token, lock root) for items of a space, in `allprop` too (RFC 4918 §9.1); not for `/dav/`
  nor the spaces it lists. `DavEntry.Path` carries the item's path for it.
- **Audit:** LOCK and UNLOCK at debug (`AccessTokenAudit.IsDetail`); a 423 logged at debug.
- **davfs2 1.7.3** (recorded): LOCK of a new name (depth 0, `Second-1800`, owner text) → 201, HEAD, PUT with a tagged
  `If` (absolute URL of the file) **and** `If-Match` of the empty file's ETag, UNLOCK; an edit: LOCK, GET with
  `If-None-Match` (304), PUT with `If` and `If-Match`, UNLOCK; renames with MOVE, `Overwrite: T`.
- **Trap:** a proxy that rewrites `Host` breaks `If` tags and `Destination` (another host: 412 / 502); `record.mjs`
  passes `Host` as sent.
- Not done: real Windows (`net use` over https), Office and Finder sequences (written from documented behaviour in
  `DavClientSequenceTests`, not recorded); KOReader's; locks shown in the web app; an administrator's unlock.

## Docs

- **Docs:** `docs/user-guide/network-drive.md` (turning on, token, address, one section per client, locks, what to
  expect), `docs/user-guide/phone-backup.md` (PhotoSync, FolderSync; Möbius Sync is a Syncthing client: no WebDAV),
  the Network drive group in `docs/administration/file-management.md`, proxy lines in
  `docs/administration/internet.md#the-network-drive-webdav` (not run by `proxy-check`: its SFE is in Local mode,
  which refuses `/dav` through a proxy). Screenshots: scene `network-drive` of `docs-screenshots/shots.mjs`. The token
  sheet's **How to connect** opens the page. Third-party clients have text steps only (no screenshots).
