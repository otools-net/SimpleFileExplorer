# Security: rules, audit and attack vectors

Code: `src/Sfe.Api/Security/`, `Program.cs`, `Endpoints/Browsing/LibraryEndpoints.cs`,
`Endpoints/Installing/InstallationEndpoints.cs`, `Core/Paths/LibraryPaths`, `Core/Access/`. Sessions and the pipeline:
[sessions-and-pipeline.md](../architecture/sessions-and-pipeline.md); rights: [rights.md](../features/rights.md).

The app is exposed to hostile visitors (guests, users of other spaces, anyone on the network, files dropped in the
library by others). Keep these rules when changing it.

## Rules

- A file of the library is **content of strangers**: never serve it so that the browser runs it on the app's origin
  (HTML, SVG, XML). `LibraryEndpoints.ServeFile` sandboxes every file and forces a download for types outside the
  media allow-list.
- Nor so that a page of the app loads it as its own script or style (`script-src 'self'` would accept it): a route
  serving library content takes its type from `LibraryEndpoints.ContentTypeOf` (`LibraryContent.SafeType`) and is
  marked `.NeverRunByPages()` (`.NeverRunByPagesButStyled()` for a book's files).
- ffmpeg gets a library file only through `Ffmpeg.LibraryInputAsync` (disk only, real media formats only), never a
  bare `-i`; a connection's file only from the connections' cache through `Ffmpeg.ConnectionInputAsync` (inside the
  cache's folder, media by its bytes: `MediaSniffer`).
- A limit per network address uses `AddressKeys.Of` (an IPv6 visitor is its /64), never `RemoteIpAddress` whole.
- A file holding a secret is written with `SecretFiles.WriteAllText`, its folder made with
  `SecretFiles.CreatePrivateDirectory`.
- An anonymous answer never carries an exception's message, a path or a log line: a fixed sentence, the detail in
  the log (or behind the setup code, as `GET api/migration`).
- Everything that runs a program or decides where data lives (ffmpeg, root, database) is set by
  whoever runs the server, never by a right alone.
- Secrets (setup code, Data Protection keys, link tokens, passwords) never go to the log store, error messages, or a
  folder served by the app.
- Something kept per caller (jobs, uploads) is matched by account id, never by a nullable id that two callers
  without an account share.
- A session's row is removed only through `SessionRows` (it keeps the live ids in memory): removing rows with
  `SessionStore` alone would leave their cookies working until the server restarts.
- A known device (`KnownDevices`, cookie `sfe.device`: account id, stamp, random device id, date; Data Protection
  purpose `Sfe.KnownDevice.v1`) changes only how a sign-in is counted, never what it needs: the password is checked
  as always; its failures count under `device:<id>`, not the address, and not towards the account's lock.
- Every new password of a local account goes through `PasswordRules` (`AccessService.NewPasswordErrorAsync`), never
  a length check of its own.
- Anything a request parses into work per item (search terms, paths, names) has a count limit, refused with the
  reason, never left to the request line's size.
- A new anonymous route (`AllowAnonymous`) is added to `AnonymousRouteTests` with why a stranger may call it: the
  test pins the list both ways.
- Every route names its right; every check of a path goes through `LibraryPaths` (lexical) **and** the served file
  must not be one of the server's own files (links can lead out of the root).
- Every route taking a library path applies the folder rules (`FolderChecks`,
  [folder-access.md](../features/folder-access.md)): answer 404 for what the subject doesn't see (never tell it apart
  from missing), check the canonical path and where it really leads, filter index queries with `Visible()` and re-check
  shown items with `Seen()`; mark the route `.FolderScoped(...)` (a test fails otherwise).
- A route that **writes** to the library also refuses (404) a place whose real path is among the server's files or in
  SFE's work folder (`FileEndpoints.Protected`), refuses names the system reads as another one, never replaces
  anything, and needs its right throughout a folder it changes as a whole (`AllowsThroughout`)
  ([new-folder-and-rename.md](../features/new-folder-and-rename.md)). `.sfe` at the root is never reachable
  ([work-folder.md](../features/work-folder.md)).
- New expensive routes (ffmpeg, full scans of the index) get a limit per caller.
- What only "this computer" may do (setup without code, fast sign-in) goes through `LocalVisitor.IsOnThisComputer`
  (loopback, not forwarded, loopback `Host`, no `Origin` / `Referer` of another host, not `Sec-Fetch-Site:
  cross-site`: a proxy that says nothing still lets the browser's headers through), never a bare loopback check
  ([local-start.md](../features/local-start.md)). It is never enough by itself to skip a secret (tunnels and other users
  of the computer are loopback visitors too): the visitor also shows a token only who started SFE has (`LocalSetupLink`,
  `FastSignIn`).
- Every answer carries COOP `same-origin`, CORP (`same-origin`; `same-site` with a data server; `cross-origin` only
  for what the Flash frame loads: `/flash/*`, `files/flash/*`) and `Permissions-Policy` (camera, microphone,
  geolocation, payment, USB closed; never full screen nor picture-in-picture). Something new loaded by a frame of no
  origin joins `SecurityHeaders.LoadedByFlashFrame`.
- Forwarded headers are read through `Sfe:Security:ForwardLimit` proxies at most (default 1), each hop after the
  connection only if trusted (`TrustedProxies`): never `ForwardLimit = null`, never `KnownProxies` cleared
  (`ForwardLimitTests`).
- The proxy blocks and the fail2ban filter of
  [docs/administration/internet.md](../../../docs/administration/internet.md) are the files of
  [proxy-check](../../tools/proxy-check/README.md) (nginx 8002, Caddy, Traefik, Apache 8007, `fail2ban/`): a change to
  one is made to the other and the check run again.
- A new way the server can be exposed that SFE can see (a setting, a kind of request) gets an item in the
  [exposure check](../features/exposure-check.md), never a silent change of an existing install's behaviour.
- A route that writes to the library asks `FileEndpoints.ProtectedFromWrites` (jobs: `IFileJobAccess.IsReadOnly`),
  not `Protected`: it also refuses a place outside the library reached through a link when
  `Sfe:Security:LinksOutsideLibrary` is `ReadOnly` (`LibraryLinks`). Reading routes keep `Protected`.
- A folder compared with a configured one (allowed roots, link targets) is compared where it really is
  (`LibraryPaths.RealPath`), never by spelling.
- A route that lets someone into an account or the server, or handles tokens, is marked `.SessionOnly()`: an access
  token may not call it ([access-tokens.md](../features/access-tokens.md); `AccessTokenRouteTests` checks the list).
- An anonymous answer doesn't tell the version nor how SFE is hosted, except while the page needing it is open (an
  update due, the setup open): `GET migration` / `GET setup` answer `""` / `other` otherwise
  (`VersionDisclosureTests`).
- Security events (failed or refused sign-ins, lockouts, wrong codes, recoveries, changes of what runs) are logged
  with `LogSecurityWarning` ([logs.md](../features/logs.md)), with the name and address, never a secret.

## Audit (2026-10-16)

A second audit (2026-11-11, findings A1–A13; fixed but A13 and what each finding lists as left) is in
[security-audit-2026-11.md](security-audit-2026-11.md). A third (2026-12-01, findings B1–B14; all fixed but A2,
open by decision), for a server on the open internet, with the settings to check before going online, is in
[security-audit-2026-12.md](security-audit-2026-12.md).

Already sound: path normalisation, PBKDF2-SHA512 210k, constant-time code compare, `X-SFE-Request` + SameSite=Lax
(no CORS), rights test on every route, tenant consistency between rights and services, space administrators can't
touch server administrators, web settings exclude executables/paths, ffmpeg arguments as a list, no raw SQL from
input, LIKE escaped, no `innerHTML` in the client.

| # | Severity | Finding | Status |
|---|---|---|---|
| 1 | High | Library files (`.html`, `.svg`, `.xml`) served inline on the app origin through `files/raw` and `files/shared` → stored XSS → admin takeover | fixed 1.47.0: `ServeFile` sandbox CSP + attachment outside media/text (`OpensInline`) |
| 2 | High | Setup code: installation routes accept it forever, set ffmpeg to any file (RCE) / root to any folder; code printed into the log store | fixed 1.47.0: server admin session + code after setup; ffmpeg name and not in a library; code to console only, renewed by `RenewSetupCode` |
| 3 | High | Windows service runs as Local System; systemd example without hardening | docs only (1.47.0): `NT SERVICE\SFE` steps, systemd hardening. Installer default unchanged (changing it would break existing installs' file access) |
| 4 | Medium | Links in the library (symlink/junction) or a root holding the data folder expose `data/keys` (forged cookies), setup code, databases | fixed 1.47.0: `ServerFiles` on raw, shared, links (real paths, 8.3 names). Hard links to those files not caught |
| 5 | Medium | No forwarded headers: behind a proxy the cookie is never Secure and all sign-ins share one rate-limit bucket | fixed 1.47.0: forwarded headers (loopback + `TrustedProxies`), `RequireHttps` |
| 6 | Medium | Lockout per account only: anyone locks the administrator out; lockout message tells which names exist | fixed 1.47.0: `SignInThrottle` per name + address, account lock at `AccountLockoutFailures` |
| 7 | Medium | No security headers (CSP, nosniff, frame-ancestors, Referrer-Policy) | fixed 1.47.0: `SecurityHeaders` (checked in headless Edge: no violations) |
| 8 | Medium | `AllowedHosts: *` → DNS rebinding | documented (`AllowedHosts` in installation.md); default unchanged (a fixed list would break existing installs' host names) |
| 9 | Low–Med | No per-caller limit on thumbnails/search/probe; editor buffers 200 MB in memory | partly 1.47.0: `RequestLimits` per account/address; the editor still buffers (1 upload at a time per caller) |
| 10 | Low | Anonymous `api/setup` tells the code file path; errors carry server paths | partly 1.47.0: code file path hidden after setup; `ex.Message` in editor/duplicates answers still open |
| 11 | Low | Shared links last up to 7 days, can't be revoked one by one | open (lowering the maximum would invalidate saved settings: needs a migration) |
| 13 | Medium | A distributed guesser can keep the administrator's account locked; recovery needed a config edit + restart | fixed 1.47.0: `AccountRecovery`, one-time console code (not the setup code: no standing secret) |
| 12 | Info | Library files that aren't media (PDF…) now download instead of opening in a tab | accepted trade-off of #1 |

## Attack vectors to test

- **Session:** brute force (direct, via proxy, spoofed `X-Forwarded-For`, a new address of one IPv6 /64 per try),
  locking another's account, a flood of names filling `SignInThrottle`, name enumeration
  (timing, lockout, disabled messages, a locked account with a wrong password), tampered cookies, stamp change ends
  sessions and links.
- **Local only:** setup without code from this computer without the setup link, with a wrong one, and with the
  right one from another address; setup without code and `api/session/start` from another address, through a local proxy
  (`X-Forwarded-For`), through a silent proxy (nginx's bare `proxy_pass`: `Origin` / `Referer` of the public name,
  `Sec-Fetch-Site: cross-site`), with a foreign `Host` (DNS rebinding), after an account exists; a start link reused,
  late, or after a second server administrator.
- **More than one proxy:** a CDN's address and the visitor's behind it with `ForwardLimit` 2 (each visitor apart);
  the default 1 (the CDN for everyone); an address spoofed in front of the visitor's (ignored); an untrusted hop
  (ends the reading); a limit of 0 or 11 (the server doesn't start).
- **Second step required:** an administrator without one reaches config and its setup only, then everything once on;
  a user isn't concerned by `Administrators`; with `Everyone` a token still works; the exposure item
  (`SecondStepRequiredTests`).
- **Second step:** the password alone signs nobody in; wrong codes wait after the limit, also from another address
  for the same account; a recovery code once; a ticket ends with a new password; an administrator turns it off; one's
  own turned off only with the password and a code (`SecondStepRouteTests`, `TotpTests`).
- **Sessions as rows:** a copied cookie after sign-out (401); a session whose row was ended (401); a 2.0 cookie adopts
  a row (`SessionRowTests`); one's other session ended, an administrator ending an account's, someone without the
  right refused, rows gone after sign out everywhere and a new password, a new address told to the other sessions
  only (`SessionListTests`).
- **Share links:** listed and one revoked (403 for it, the other works); another account's revoke (404);
  an administrator's revoke-all; a token of 2.0 (no row id) still works; expired rows swept (`ShareLinkTests`).
- **Known device:** the account locked by six addresses, its known browser signs in and a stranger with the password
  doesn't; a copied cookie waits after the limit; the administrator's cookie gives nothing for another account
  (`KnownDeviceTests`).
- **Sign out everywhere:** one's own (the other session ends, this one stays, a token still works); an
  administrator's on another account (its session ends); a space administrator on a server administrator (403)
  (`SignOutEverywhereTests`; e2e `accounts.spec`).
- **Weak passwords:** a common one, the account's name, an administrator's of 11 characters, on create, update and
  one's own change (refused); one set before (signs in, told `passwordWeak`) (`PasswordRuleRouteTests`,
  `PasswordRulesTests`).
- **The server as a relay:** typed hosts outside `AllowedHosts` (HTTP rule, `CheckTypedHost`); the eleventh failed
  provider sign-in of an hour answers 429 (`ConnectionRelayTests`).
- **Hostile searches:** 41 terms, or 1 001 characters, in the library's search (400 with the reason under `q`,
  `SearchLimitRouteTests`, `SearchQueryTests`).
- **Lockout noise:** five wrong tokens of one lookup from an address, then another token of that address (works),
  then many different lookups (the address refused); repeated recovery asks (`RecoveryNoticesTests`; the console box
  only for a new code: by review).
- **Password resets by e-mail** ([mail](../features/mail.md)): enumeration (the same answer, as fast, for an
  account with an address, without, disabled, unknown; a wrong code the same for a real and an unknown name), a
  hostile `Host` / `X-Forwarded-Host` (the link only at `Sfe:PublicAddress`, the code in the fragment), code guessing
  (wrong codes count as wrong sign-ins, the right one waits too), a code used twice or after a new password, mail
  bombing one mailbox (case and spaces varied: one message a minute, 5 an hour) and a flood of names (the mail still
  goes): [reset-attacks](../../tools/reset-attacks/README.md), local, about two minutes (2026-12-01: 15 of 15
  passed); run it after a change to the
  reset routes, `MailResets`, `ResetCodes` or the limits (`PasswordResetRouteTests`, `PasswordResetLimitsTests`,
  `ResetCodesTests`).
- **From outside, all at once:** [security-check](../../tools/security-check/README.md) (Docker, the documented
  proxy): run it after a change to the pipeline, the headers, the cookie or the sign-in limits.
- **Exposure check** ([exposure-check](../features/exposure-check.md)): a silent proxy noticed from `Origin` /
  `Referer` and told once, not from another site's page (`cross-site`), nor a proxy that says so, nor a page of
  this computer; http from a public address vs. a private one; https seen without "use https only"; the route
  refused without `server.settings`; "use https only" saved, read back and the cookie Secure only after a restart.
- **Local mode** ([server-modes.md](../features/server-modes.md)): any route but setup/session/installation/migration
  from another computer (also via a local proxy, a silent one, or a foreign `Host`); a non-administrator signing in, or
  keeping a session made before the switch or before losing the Administrators group; guest access with
  `AnonymousGuests` on in the configuration; switching External → Local from the web. Known gaps: an external player's
  file link made before the switch works until it expires (`LibraryEndpoints` checks its claims, not the session), and a
  file job started before keeps running (`FileJobAccess`).
- **External mode:** `PUT api/installation` with a root or ffmpeg (alone, with `Mode: External`, with a forged lock
  state), a space created outside `AllowedRoots`, the setup without a code on a server configured External, a fast
  sign-in link on External.
- **Setup/installation/migration:** every route after setup with and without code and session; ffmpeg path to a
  non-ffmpeg program or a file of a library; root at `C:\` or `/` or around the data folder; old-code tokens; Recover
  left on.
- **Authorization:** each route × anonymous/guest/user/space admin/server admin; `X-SFE-Tenant` and cookie mismatches;
  space admin vs server admin and shared accounts; guest-forbidden rights.
- **Paths:** `..`, encoded separators, `\`, `C:`, `::$DATA`, `CON`, trailing dots/spaces, NUL, long names; links and
  junctions out of the root and onto the data folder (also to write there: `FileRouteTests`); with
  `LinksOutsideLibrary: ReadOnly`, every writing route through a junction leaving the root (`LibraryLinkTests`); a
  space rooted through a link in an allowed root (`TenantTests`); hard links in duplicate
  removal; `.sfe`, `.SFE.`, `ChildDir/../.sfe` and its 8.3 name.
- **Folder rules:** a hidden folder through case variants, `Private.`, `PRIVAT~1`, a junction or link from a visible
  folder (raw, listing, search after a scan), a path-only folder's own files, counts (tags, duplicates, listings),
  covers, siblings, quick links, scan status, a shared link made before the rule, the editor's output folder,
  duplicate removal keeping a hidden copy; a user in two groups (rights stay with the group granting them).
- **Content:** `.html`/`.svg`/`.xml`/polyglot files via raw, shared and download; a library `.js`, `.css` or `.wasm`
  loaded as `<script>`, worker or style sheet (`Sec-Fetch-Dest`, `LibraryContentTests`); a playlist, concat script or
  `.avs` named as a video given to ffmpeg (`FfmpegInputTests`); pictures of another site under the app's policy;
  `<script>` in file, folder and tag names; external player and data server URLs (`javascript:` variants).
- **Archives** ([archive-viewer.md](../features/archive-viewer.md),
  [archive-reading.md](../features/archive-reading.md)): names leaving the archive (`../`, `C:\`, `\\server`, `...`),
  links in tar/7z/rar, a directory claiming more entries than it holds, an entry inflating past its declared size,
  overlapping or outside offsets, a ratio past the limit, an `.html`/`.svg` entry opened (attachment, sandboxed), a
  token with `..` or for a hidden or protected folder, an entry deep in a solid block or a compressed tar opened again
  and again (`MaxSkippedMegabytes`, `ArchiveReaderTests`), reads of many archives started by one caller (30 a minute,
  `CatalogBuildLimits`), a 7z whose list is huge (held whole by SharpCompress: refused past `MaxSevenZipListMegabytes`
  from its declared size, before reading); passwords: guessing through `unlock` (10 a minute per caller), another
  account's or space's unlock id, an unlock after sign-out or a change of the archive, the password in logs, errors,
  answers or URLs (only the unlock id is), encrypted names written under the cache (`ExploreRouteTests` scans it);
  extracting: every name above written outside the target, a link followed by a later entry (`escape` then `escape/x`),
  a file in the way of a folder, a lying size or CRC left as a whole-looking file, the disk filled past the margin,
  extracting into `.sfe` or a server-files junction, an archive holding `.sfe/` or `SFE~1/` extracted at the root (never
  placed nor replacing the work folder), a password in the job's view or the log (`ArchiveExtractorTests`,
  `ExtractJobTests`); compressing: a hidden folder reached through its parent, a link followed, the zip put into itself,
  the server's files or a work folder in the zip, the password in the job's view or the log (`CompressJobTests`,
  `FileJobRouteTests`).
- **Flash movies** ([flash-viewer.md](../features/flash-viewer.md)): a movie (Ruffle runs it) calling `api/` with
  `URLLoader`, custom headers (`X-SFE-Request`) or `getURL("javascript:…")`; `navigateToURL`, `_blank`, `_top`;
  `ExternalInterface`; the frame opened alone (`flash/player.html`: still sandboxed by its CSP) or framed by another
  site; a flash link's entry with `..`, encoded separators, a hidden subfolder, `.sfe`; an external player's token on
  the flash route and back; links of a disabled account, after a rule, with `Player:Flash` off. Checked 2026-10-25: the
  frame sends no cookie (`Origin: null`), `javascript:`/`_blank` do nothing (`FlashRouteTests`, spike in headless Edge).
- **Connections:** see [Connections](#connections) below.
- **Access tokens:** see [Access tokens](#access-tokens) below.
- **Passkeys** (WebAuthn): every threat and its test in [passkeys](../features/passkeys.md#threats-and-answers).
- **Single sign-on** (OpenID Connect): every threat and its test in
  [single-sign-on-security](../features/single-sign-on-security.md) (`SingleSignOnRouteTests`,
  `SingleSignOnAccountTests`, `SingleSignOnSetupTests`).
- **Public shares** (people without an account): every threat and its test in
  [public-shares-security](../features/public-shares-security.md) (`SharedSecurityTests`, `SharedRouteTests`).
- **CSRF/framing/rebinding:** cross-site POST without the header, framing the app, foreign `Host`.
- **DoS:** floods of thumbnails/probes as a guest, `*` searches, big covers requests, parallel editor uploads, streams.
- **Secrets at rest:** backup content, log store and log files, permissions of `data/`.

## Connections

External storage linked to an account, a library or the server ([connections.md](../features/connections.md)). Rules
kept by the code: a connection one may not use answers 404 (never told apart from missing), never opened by an
administrator for another account; credentials only protected (Data Protection, purpose `SFE.Connections`); every
outbound call through `OutboundPolicy` ([connection-providers.md](../features/connection-providers.md)); folder rules
checked before any provider call ([connection-folder-rules.md](../features/connection-folder-rules.md)); remote
content served under the library's sandbox (`RemoteFileResult`).

| Vector | Tested by |
|---|---|
| Another account's private connection by id (browse, raw, properties, write routes, uploads, transfers, retry): 404; only removed by the server's administrators, never opened | `ConnectionFileRouteTests.NothingOutsideTheRootNorAnotherAccountsConnectionIsReached`, `ConnectionWriteRouteTests`, `ConnectionUploadRouteTests.AnUploadIsItsOwnersOnly`, `TransferRouteTests`, `TransferRetryTests.AnotherAccountFindsNothingToRetry`, `ConnectionRouteTests.AnotherAccountsConnectionIsNotFound…`, `ConnectionAccessTests` |
| A library-level connection from another library; a server-level one in a library it isn't offered to | `ConnectionAccessTests`, `ConnectionRouteTests.AServerConnectionIsOfferedThenGivenToTheLibrarysGroups` |
| Connections turned off, a kind or level taken out of the settings | `ConnectionAccessTests.TheServerSettingsTurnConnectionsOff`, `ALevelTakenOutOfTheSettingsIsNotUsed` |
| OAuth: another account's state, a state reused (spent by any attempt), late (10 minutes), forged; a code completed twice; the callback signed out or refused; an authorize at a level the account may not create; a right lost mid sign-in | `ConnectionSignInFlowTests`, `ConnectionSignInRouteTests` |
| Signing in again by someone who may not manage it; another provider account told | `ConnectionSignInFlowTests.OnlyWhoMayManageItSignsAConnectionInAgain`, `SigningInAgainKeepsTheConnectionAndTellsAnotherAccount` |
| Paths: `..`, encoded separators, names the provider folds (case, trailing dots), above the connection's root, too long | `RemotePathsTests`, `ConnectionFileRouteTests`, `ConnectionWriteRouteTests.TransfersRefuseFoldersIntoThemselvesPathsOutsideAndOtherWords`, `ConnectionUploadRouteTests.BadNamesAndTargetsLeavingTheRootAreRefused` |
| A read-only connection or a Read group level on every writing route and on both sides of a transfer | `ConnectionWriteRouteTests.AConnectionOnlyReadIsNotChanged…`, `ConnectionUploadRouteTests.AConnectionOnlyRead…`, `TransferRouteTests.…OneOnlyReadIsNotWritten`, `ConnectionFolderAccessRouteTests.AReadOnlyConnectionCapsEveryRule` |
| A hidden folder through listing (totals, later pages), raw, properties, write routes, uploads (also hidden meanwhile), zips (at both steps), transfers; a hidden name taken; a job after a rule changed | `ConnectionFolderAccessRouteTests`, `ConnectionFolderAccessJobTests`, `RemoteListingFilterTests`, `RemoteTransferEndpointTests` |
| A user in two groups: a right of one group added to the level of another | `ConnectionFolderAccessRouteTests.ARightCountsOnlyAtTheLevelOfTheGroupGrantingIt`, `ConnectionPoliciesTests` |
| A folder rule escaped by a move (more people let in, another library's rules, moved out, deleted, renamed outside SFE) | `ConnectionRuleFollowingRouteTests`, `ConnectionPoliciesTests` (id match) |
| Secrets (refresh tokens, app secret, PKCE verifier) in answers, settings, logs, backups, URLs | `ConnectionProviderRouteTests.TheSecretIsWrittenButNeverReadBack`, `ConnectionCredentialsTests` (other keys read nothing); logs, backups and the job view: by review only |
| Remote content: `.html` / `.svg` served from a connection (sandboxed, attachment); a script loaded by a page | `ConnectionFileRouteTests.AFileIsServedWholeOrInPartSandboxed` (`.html`; the rest shares `FilePolicy` with the library) |
| Floods: listings and reads as one caller; a provider asking to wait; a transfer of millions of items (bounded memory: pages, depth first) | `ConnectionGatesTests`, `ConnectionFileRouteTests.WhileTheProviderAsksToWaitNobodyCallsIt`, `TransferCallsTests`; `ConnectionLimitTests` (per-caller limit `RequestLimits.Connections`: its numbers and the routes carrying it); the transfer's memory: by review only |
| Outbound: a host outside the provider's rule, http, a redirect; later providers: an address typed by a person pointing at loopback or the LAN, a redirect to one; the LAN hidden in IPv6 (NAT64, 6to4, Teredo, IPv4-compatible) or a special-use range | `OutboundPolicyTests`, `S3ProviderTests.ThisComputerAndItsNetworkAreNotCalledUnlessAllowed` |
| Webhooks ([webhooks](../features/webhooks.md#threats)): an address on loopback or the LAN (typed, or a name resolving there at connect), a redirect, a host outside `AllowedHosts`; the secret listed; paths or summaries the creator can't see | `WebhookRouteTests`, `WebhookDeliveryTests`, `WebhookPayloadTests` |
| A connection's index rows told to someone who can't see them: search (pages, counts, coverage), tags (dialogs, scope counts, tag counts), "Everywhere", an account's own connection by the library's administrators, hidden folders (also renamed outside SFE, found by id) | `ConnectionSearchRouteTests` (`AnAccountsOwnConnectionIsSearchedByItsOwnerOnly`, `FolderRulesLeaveHiddenFilesOutOfPagesAndCounts`), `RemoteIndexSearchTests` (`FolderRulesAreConditionsOfTheQueryCountsIncluded`, `AFolderHiddenByItsIdHidesEverythingBelowItWhereverItIsNow`, `RemovedRowsAndOtherConnectionsAreNeverFound`), `ConnectionTagRouteTests` (`HiddenFilesAreNeitherTaggedNorCountedNorShown`, `AnAccountsOwnConnectionsTagsAreItsOwnersOnly`: tag counts stay the library's files), `RemoteFileTagsTests.AnIndexOfAnotherAccountHoldsNoFileToTagNorItsTags`, `ConnectionIndexRouteTests.OpeningAConnectionIndexesItAndOnlyItsOwnerSeesWhereItStands`; "Everywhere" asks each location's own route (`everywhere.spec.ts`) |
| Index rows left when a connection is removed, no longer offered to the library, or turned off (kept, but no route reads them) | `ConnectionIndexRouteTests.RowsGoWhenTheConnectionIsRemovedOrNoLongerOfferedToTheLibrary`, `ConnectionSearchRouteTests.AConnectionTurnedOffKeepsItsRowsButNobodySearchesOrReadsTheirTags`, `ConnectionIndexerTests.AnotherRootFolderOrAccountDropsTheRowsFirst` |
| Previews of a hidden folder (thumbnails, text, video streams; another case of its name), another account's private connection: 404, no provider call; cache keys never from the request (id and version from the index row or the provider) | `ConnectionPreviewRouteTests.NoThumbnailOfAHiddenFileOrOfAnotherAccountsConnection`, `TextIsReadOnlyAndRefusedWhereTheFolderIsHidden`, `AVideoOfAHiddenFolderIsNeitherProbedNorPlayed` |
| The content cache filled by one caller, a huge file (also one growing past its told size), many parallel previews of one file, a file changing while cached, a cache in a served folder | `ConnectionContentCacheTests` (`ACallerDownloadsOnlyAFewFilesAtOnce`, `AFileOverTheLimitIsNeverDownloaded`, `AProviderSendingMoreThanItToldIsCutOff`, `ManyRequestsForOneFileDownloadItOnce`, `AFileChangedAtTheProviderIsFetchedAgainAndItsOldVersionGoes`, `TheFilesUsedLongestAgoGoFirstButNotOneBeingRead`, `TheCacheTakesNothingWhenItIsOffOrInAFolderTheAppServes`), `ConnectionPreviewRouteTests.AFileChangedAtTheProviderGetsANewThumbnail` |
| A remote playlist, concat script, page or SVG named as media given to ffmpeg (thumbnail, probe, stream, sizes) | `MediaSnifferTests`, `ConnectionContentCacheTests.AScriptNamedAsAVideoIsCachedButNeverGivenToFfmpeg`, `ConnectionPreviewFfmpegTests.AScriptNamedAsMediaIsNeitherThumbnailedNorPlayedAndNotFetchedTwice` (needs ffmpeg); served files keep `RemoteFileResult`'s sandbox |
| A removed connection's cached thumbnails and files (removed by the route, with an account, while the server was off) | `ConnectionContentCacheTests.OldFilesAndRemovedConnectionsAreSweptAndARemovedConnectionLeavesNothing` (the route's `Forget`: by review) |
| The client naming a provider's host (fully local) | `ApiTests.WebClientHasNoExternalResources` |
| Local mode: connections for the administrators on this computer, nothing new answering other computers | `ServerModeTests.ALocalServersConnectionsAnswerOnlyItsOwnComputer` (the administrator's session from another computer: 403 `local-only`) |
| An access token limited in rights or library using connections | by review only: `ConnectionJobAccess` checks each item with the token's rights (`ConnectionJobSubject.Token`); routes go through `CurrentAccess` like every other |

## Access tokens

Personal access tokens (`Authorization: Bearer`, [access-tokens.md](../features/access-tokens.md)). Tests:
`AccessTokenAuthenticationTests` (Auth), `AccessTokenRouteTests` (Route), `AccessTokenServiceTests` (Service),
`AccessTokenJobTests` (Job).

| Vector | Tested by |
|---|---|
| A token of a disabled or deleted account | Auth `ATokenOfADisabledOrDeletedAccountStopsWorking` |
| An expired or revoked token, a wrong secret, a malformed token: all the same 401, no `Set-Cookie` | Auth `WrongExpiredAndRevokedTokensAreRefusedAlike`, Service `WrongMalformedExpiredAndRevokedTokensFindNothing` |
| A right the account lost since the token was made; a right beyond the token's list | Auth `ATokenHasItsOwnRightsAmongWhatItsAccountHoldsNow` |
| A token limited to a library sent with another library's `X-SFE-Tenant`; an unknown library; an account removed from the token's library | Auth `ATokenStaysInItsSpaceAndTheSpacesItsAccountReaches` |
| A token on a session-only route: making or listing tokens, revoke all, password, sign-in, installation, setup | Auth `RoutesForSessionsOnlyRefuseTokens`; Route `EveryRouteLettingSomeoneInOrHandlingTokensIsForSessionsOnly` (the list both ways) |
| Guessing: wrong tokens from one address, from one IPv6 /64 (the address is then refused every token) | Auth `WrongTokensAreThrottledPerAddressAndTheSecretIsNeverLogged` |
| A known lookup with a wrong secret: same answer as an unknown lookup | Auth `WrongExpiredAndRevokedTokensAreRefusedAlike` (same 401); same timing by review only (`FixedTimeEquals`, an unknown lookup compared with a zero hash) |
| Local mode: a token from another computer, a non-administrator's token | Auth `ALocalServerTakesTokensOfItsAdministratorsOnItsOwnComputerOnly` |
| A request with a cookie and a bearer (the bearer decides; a wrong bearer never falls back to the cookie) | Auth `WithACookieAndABearerTheBearerDecides` |
| A bearer on `<img>`-style GET routes (raw, thumbnails) | by review only: browsers never send a bearer by themselves; GET routes take it like `config` (Auth `ABearerActsAsItsAccountWithoutCookieNorRequestHeader`) |
| The token in the query (`?access_token=`) | Auth `ABearerActsAsItsAccountWithoutCookieNorRequestHeader` (refused) |
| The secret in the log (wrong tokens, audit lines) | Auth `WrongTokensAreThrottled…`, `ChangesMadeWithATokenAreLoggedWithTheAccountAndTheToken` |
| The secret in the database or backups (only its SHA-256 kept) | Service `TheSecretIsShownOnceAndOnlyItsHashIsKept`; backups by review only (they copy the database) |
| The secret in problem answers | by review only (`ProblemLog` names the token by `BearerTokens.Describe`, never its secret) |
| A space administrator revoking a server administrator's token, or another space's | Route `AdministratorsSeeAndRevokeTheTokensOfTheirSpacesOnly` |
| A job started with a token: an item beyond the token's rights; the token revoked while it runs | Job `ATokenWithoutTheRightToDeleteReplacesNothing`, `RevokingTheTokenStopsTheItemsLeftButNotASessionsJob` |
| Tokens switched off: none made, none accepted | Route `TokensTurnedOffAreNeitherMadeNorUsed` |
| More tokens than allowed; a longer life; rights or a library the account doesn't hold | Service `AnAccountHoldsAtMostTheTokensAllowed`, `ATokenLivesNoLongerThanAllowed`, `ATokensRightsAndLibraryAreAmongTheAccounts` |
| An access token limited in rights or library using connections | see [Connections](#connections) (by review only) |
| External player and Flash links made with a token | known gap: they carry the account, not the token (see [access-tokens.md](../features/access-tokens.md#gotchas)) |

## Decisions of the 2026-12 audit

Taken while addressing [security-audit-2026-12](security-audit-2026-12.md) (its plan is done and removed; git keeps
it). They hold for later work:

- **Nothing protective is switched on silently on an existing install** (`RequireHttps`, `AllowedHosts`, the second
  step, `LinksOutsideLibrary`): the exposure check proposes; new installs may start safer (links read-only).
- **The second step is TOTP or a passkey** (offline, fully local): no SMS or e-mail. Optional per account, required
  only by `Sfe:Security:RequireSecondStep`. Passkeys came with F3 (2026-12-06, [passkeys](../features/passkeys.md)).
- **Access tokens and the fast sign-in link skip the second step**: a token is made by a signed-in account and is
  itself a long secret; the link works once, from this computer, with a token only its starter has.
- **The lock by failures stays**, softened by the known-device cookie rather than replaced by growing delays: no
  stored state, and the owner keeps getting in.
- **The internet server is the Docker image** (owner): proxies on the host or in another container come first in the
  docs; the Windows service stays Local System (A2 open, documented).
- **The weekly image rebuild republishes `latest` and the newest version's tags** (owner), built from its git tag.
