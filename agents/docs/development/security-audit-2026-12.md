# Security audit (2026-12-01): SFE on the open internet

Code: `src/Sfe.Api/Security/`, `src/Sfe.Api/Program.cs`, `src/Sfe.Api/Endpoints/` (session, setup, installation,
migration, help, connection sign-in, library files), `src/Sfe.Core/Access/`, `src/Sfe.Core/Connections/Outbound*.cs`,
`src/Sfe.Web/src/app/formats/markdown/`, `Dockerfile`, `docker-compose.yml`, `docs/installation.md`.
Rules and the first audit: [security.md](security.md); the second audit (A1–A13):
[security-audit-2026-11.md](security-audit-2026-11.md).

Audited at SFE 2.0.0-rc.1 (`edge`, commit `94603581`). The question asked: SFE will be reachable from the internet;
what lets a stranger in?

Compacted on 2026-12-02: a fixed finding keeps what it was and its fix; the analysis and the possible fixes weighed
are in this file's history (`git show 09791ab5:agents/docs/development/security-audit-2026-12.md`).

## Summary

- No way was found for a visitor without an account to read files, sign in as someone, or run anything, on a server
  configured as [docs/installation.md](../../../docs/installation.md) says (https reverse proxy that forwards the
  visitor's address, External mode).
- The risks found are of three kinds: **the way the server is put on the internet** (B1, B2: a common proxy set-up
  silently weakens several protections, and SFE doesn't notice or warn), **the password as the only barrier** (B3, B4,
  B6), and smaller hardening gaps (B5, B7–B11).
- Still open from the earlier audits and heavier on the internet than at home: links followed out of the library by
  default (A1), the Windows service as Local System (A2), share links that can't be revoked (#11). See B12.
- Dependencies today: `dotnet list package --vulnerable --include-transitive` and `npm audit --omit=dev` report
  nothing.

Every finding is fixed (2026-12-01, by the plan "internet-exposure", done and removed: git keeps it; its decisions are
in [security.md](security.md#decisions-of-the-2026-12-audit)) but A2 of B12, open by decision.

| # | Severity | Finding | Needs |
|---|---|---|---|
| B1 | Medium | A reverse proxy that sends no forwarding headers (nginx by default) makes every visitor "this computer": Local mode's gate opens, all visitors share one sign-in limit, the cookie isn't Secure (confirmed live; Apache never says https) | that proxy set-up |
| B2 | Medium | SFE neither enforces nor warns about unsafe exposure: plain http, `RequireHttps` off, `AllowedHosts: *` (mostly fixed: exposure check) | a server put online with the defaults |
| B3 | Medium | The password is the only barrier: no second factor, 8 characters, no common-password check | a guessed, reused or phished password |
| B4 | Low–Medium | Lockouts as a weapon: anyone keeps an account locked; one wrong token blocks an address for every token; recovery requests flood the console | a known account name |
| B5 | Low | Anonymous answers tell the exact version and how SFE is hosted | — |
| B6 | Low | A copied session cookie works until the password changes; no "sign out everywhere", no list of sessions | a stolen cookie |
| B7 | Low | `OutboundPolicy.IsPublic` misses address forms that carry a private IPv4 address | a right to make connections + NAT64/6to4 on the server's network |
| B8 | Low | SFTP / FTP connections reach any public host and port: the server as a relay | a right to make connections |
| B9 | Low | Share links: up to 7 days, no single revocation (first audit #11) | a leaked link |
| B10 | Low | No `Cross-Origin-Opener-Policy`, `Cross-Origin-Resource-Policy`, `Permissions-Policy` | — |
| B11 | Low | No vulnerability check of the dependencies in CI (A12's left part) | — |
| B12 | — | Open from before: A1 (links), A2 (service account), ffmpeg as native code on strangers' files | |

## What was done, and what was not

- **Read:** the pipeline and its order (`Program.cs`, `RequestGuard`, `ApiRoutes`, `LegacyApiPaths`,
  `TenantMiddleware`, `SecurityHeaders`, rate limits), every `AllowAnonymous` route (session, setup, installation,
  migration, help, shared and flash links), sign-in, throttle, recovery, password hashing, the session cookie, access
  token authentication and format, `CurrentAccess`, guest rights, `LocalVisitor`, `ServerModes`, the outbound policy
  of connections and the OAuth routes, the default rights of connections, `ServeFile`, the Markdown renderer, the
  Dockerfile and compose file, the user documentation on proxies.
- **Run:** the two dependency audits; greps of the server for raw SQL, regular expressions on input, started
  programs, XML readers; of the client for HTML sinks and browser storage.
- **Not done:** nothing was attacked on a running server and no test was run: findings come from reading. B1 was
  confirmed afterwards with real proxies (see it).
- **Not read, or only their entry points:** archives (reading, extraction, compression), the search parser, file
  jobs, uploads, text and picture editor routes, sync jobs and transfers, each connection provider's own code
  (Dropbox, Google Drive, WebDAV, Nextcloud, SFTP, FTP), tags, tasks, logs, settings routes, and the Angular client
  beyond the greps and the Markdown renderer. [security.md](security.md) lists the tests covering several of them.

## Found sound

- **Before sign-in:** every non-GET of `/api` needs `X-SFE-Request` (no CORS), sign-in included; the cookie is
  HttpOnly and SameSite=Lax. The GETs that change something are the fast sign-in link (one-time token, this computer)
  and the OAuth return (state bound to the session's account, used once).
- **Path guards:** `RequestGuard` and `TenantMiddleware` decide by `StartsWithSegments` on the path after
  `LegacyApiPaths` rewrote it, before routing: the unversioned aliases meet the same checks.
- **Sign-in:** PBKDF2-SHA512 210k; unknown names cost the same; limits per name + address (`AddressKeys`: an IPv6
  /64 is one address); a locked account only says so to the right password.
- **Setup, installation, update:** the setup code is 16 generated characters; after setup the installation routes
  also need a signed-in server administrator; the code-less setup needs the link token, not just loopback; the
  backup link of the update page is one-time.
- **Recovery:** the code never leaves the server's console and file; the answer is the same for every name; guesses
  are rate-limited and the code is as long as the setup code.
- **Access tokens:** 256 random bits, only the SHA-256 kept, fixed-time compare, refused in the query string, never
  falling back to the cookie.
- **Guests:** off per space by default (`GuestAccess`), one switch turns them off everywhere
  (`Sfe:Security:AnonymousGuests`), none of the connection rights is ever a guest's.
- **Connections:** rights go to Administrators only by default; https only; fixed hosts per provider; for typed
  addresses the address connected to is the one checked (no DNS rebinding), redirects are not followed, a proxy is
  not used; private addresses only by configuration. OAuth lands on fixed client pages, never an address from the
  request.
- **Content:** library files are sandboxed and typed safely; Markdown is rendered without HTML, sanitised, links and
  pictures rewritten; the client has no `innerHTML` nor `bypassSecurityTrust…`; browser storage holds no secret.
- **Input handling:** no SQL built from input; sync patterns compile to non-backtracking expressions with length
  limits; the WebDAV XML reader prohibits DTDs; ffmpeg arguments are a list.
- **Docker image:** not root, External mode, ffmpeg and root from the environment, library mounted read-only in the
  example.

## Findings

### B1 — A proxy without forwarding headers makes everyone "this computer" (Medium)

- **Was:** A reverse proxy that sends no forwarding headers (nginx by default) makes every visitor "this computer":
  Local mode's gate opens, all visitors share one sign-in limit, the cookie isn't Secure (confirmed live; Apache
  never says https).
- **Confirmed live (2026-12-01,** [proxy-check](../../tools/proxy-check/README.md)**):** the Docker image in Local
  mode on `localhost:8080`, each proxy on the same computer (sharing its network) terminating TLS, two visitors from
  other addresses (a = .10, b = .11):

  | Proxy | Host SFE is given | Address seen | Local gate | Cookie Secure | a's failures block b |
  |---|---|---|---|---|---|
  | nginx, bare `proxy_pass` | `localhost:8080` | `::1` / `127.0.0.1` | **passes** | **no** | **yes** |
  | nginx + the three `proxy_set_header` | `sfe.test` | visitor's | refuses | yes | no |
  | Caddy `reverse_proxy` | `sfe.test:8003` | visitor's | refuses | yes | no |
  | Traefik | `sfe.test:8004` | visitor's | refuses | yes | no |
  | Apache `ProxyPass` | `localhost:8080` | visitor's | refuses | **no** | no |
  | Apache + `ProxyPreserveHost On` | `sfe.test:8006` | visitor's | refuses | **no** | no |

  - Behind bare nginx every visitor is "this computer" and all share one address. Its `localhost` alternates `::1` and `127.0.0.1` between
    requests, so the shared sign-in limit is split in two keys (ten tries before a name is blocked for everyone,
    not five).
  - **New: Apache never sends `X-Forwarded-Proto`**, with or without `ProxyPreserveHost`: SFE sees http, the cookie
    isn't Secure (unless `RequireHttps`), and an exposure check reading the scheme would think the site is plain
    http. Its block in the docs needs `RequestHeader set X-Forwarded-Proto "https"` (mod_headers). Its
    `X-Forwarded-For` alone keeps Local's gate closed and the visitors apart.
  - Not checked: IIS (ARR) cannot run here.
  - The documented Apache block (plan 1.5: `ProxyPreserveHost On` + `RequestHeader set X-Forwarded-Proto "https"`,
    port 8007 of the check): host `sfe.test:8007`, visitor's address, gate refuses, **cookie Secure**, limits apart.
- **Status: fixed** (2026-12-01, plan 1.1–1.6). "This computer" part (1.1): `IsOnThisComputer` also refuses an `Origin` /
  `Referer` of another host and `Sec-Fetch-Site: cross-site`; the proxy check's browser-like visitor is refused
  behind bare nginx. Detection fixed (1.2, 1.3); documentation **fixed** (1.5:
  [docs/administration/internet.md](../../../docs/administration/internet.md), each block checked by proxy-check).
  More than one proxy **fixed** (1.6: `Sfe:Security:ForwardLimit`). Left by choice: the shared sign-in limit behind
  a silent proxy (only the documentation and the warning address it).

### B2 — Unsafe exposure is neither refused nor told (Medium)

- **Was:** SFE neither enforces nor warns about unsafe exposure: plain http, `RequireHttps` off, `AllowedHosts: *`
  (mostly fixed: exposure check).
- **Status:** **fixed** (2026-12-01, plan 1.3, 1.4, 1.5): the exposure check (overview card, checklist item,
  security log at start), "use https only" on the installation page, the page "Putting SFE on the internet" and the
  compose file's `127.0.0.1:8080:8080` variant behind a proxy ([docs/docker.md](../../../docs/docker.md)).

### B3 — The password is the only barrier (Medium)

- **Was:** The password is the only barrier: no second factor, 8 characters, no common-password check.
- **Status: fixed** (2026-12-01, plan 4.1, 5.2c, 5.3): the commonest passwords, the account's name and
  administrators' passwords under 12 characters are refused as new ones, a weak password set before is told at
  sign-in; a second step (TOTP, recovery codes; required by `Sfe:Security:RequireSecondStep`); a sign-in from a new
  address told to the other sessions.

### B4 — Lockouts used against the owners (Low–Medium)

- **Was:** Lockouts as a weapon: anyone keeps an account locked; one wrong token blocks an address for every token;
  recovery requests flood the console.
- **Status: fixed** (2026-12-01, plan 2.4, 4.3): tokens counted per address and lookup part (the address blocked
  after 20 different wrong lookups); the recovery box printed only for a new code, its log lines at most once a
  minute; the fail2ban filter documented (1.5); the known-device cookie (`KnownDevices`): the owner's browser signs in
  through the account's lock and others' address blocks, its own failures counted per device.

### B5 — Version and hosting told to anyone (Low)

- **Was:** Anonymous answers tell the exact version and how SFE is hosted.
- **Status: fixed** (2026-12-01, plan 2.1): `appVersion` `""`, `databaseVersion` null and `hosting` `other` for a
  stranger once nothing is due / the setup is closed; told with the setup code or a session. No schema change.

### B6 — Sessions end only with the password (Low)

- **Was:** A copied session cookie works until the password changes; no "sign out everywhere", no list of sessions.
- **Status: fixed** (2026-12-01, plan 4.2, 5.2): sign out everywhere, for oneself (right `account.sessions`) and by
  an administrator under the rule of passwords; sessions as rows (signing out ends one on the server; listed and
  ended one by one; new addresses told).

### B7 — Private addresses hidden in other forms (Low)

- **Was:** `OutboundPolicy.IsPublic` misses address forms that carry a private IPv4 address.
- **Status: fixed** (2026-12-01, plan 2.3): `PublicAddresses` reads the IPv4 address NAT64, 6to4, Teredo (server and
  inverted client) and IPv4-compatible addresses carry; refuses `192.0.0.0/24`, `198.18.0.0/15`, the documentation
  nets (IPv4 and `2001:db8::/32`), local-use NAT64 `64:ff9b:1::/48` and discard-only `100::/64`.

### B8 — The server as a relay to other hosts (Low)

- **Was:** SFTP / FTP connections reach any public host and port: the server as a relay.
- **Status: fixed** (2026-12-01, plan 6.1): `Sfe:Connections:AllowedHosts` for typed addresses (HTTP rule and
  SFTP / FTP before resolving), `ProviderSignInLimit` (10 refusals an hour per account on the sign-in routes; the
  filter must be the registered instance: `AddEndpointFilter<T>` made one per request), the rights' descriptions.

### B9 — Share links can't be revoked one by one (Low)

- **Was:** Share links: up to 7 days, no single revocation (first audit #11).
- **Status: fixed** (2026-12-01, plan 5.1): table `ShareLinks` (migrations `ShareLinks` on SQL Server and
  PostgreSQL, created by the model on SQLite), the row id in each new token (`FileLinkClaims.Link`), a revoked or
  missing row refused; "Share links" on My account, "Revoke the links it gave" for administrators; expired rows swept
  hourly. Flash links unchanged: 12 hours, ended by a new stamp (decided in the step).

### B10 — Isolation headers (Low)

- **Was:** No `Cross-Origin-Opener-Policy`, `Cross-Origin-Resource-Policy`, `Permissions-Policy`.
- **Status: fixed** (2026-12-01, plan 2.2): COOP `same-origin`, CORP `same-origin` (`same-site` while a data server
  is set: it may be this SFE under a sibling name; a server of another site gets no cookie anyway), `cross-origin` for
  `/flash/*` and `files/flash/*` (all the frame of no origin loads), `Permissions-Policy` closing the five.
  `IsolationHeadersTests`; the viewers' e2e spec now plays a Flash movie (Chromium; WebKit was already refused by
  `connect-src 'self'` in the opaque frame: fixed apart).

### B11 — No dependency check in CI (Low)

- **Was:** No vulnerability check of the dependencies in CI (A12's left part).
- **Status: fixed** (2026-12-01, plan 2.5): `.github/workflows/dependencies.yml` and `image-rebuild.yml`; both
  commands checked locally (no finding), the workflows seen only once pushed.

### B12 — Open from the earlier audits, seen from the internet

- **A1, links followed out of the library (default `Follow`):** new installs get `ReadOnly` since plan 6.3 (written by
  the setup); existing installs keep `Follow` and the exposure check proposes `ReadOnly`; A2 stays open by decision
  D9 (documented). Before: with uploads open to accounts from the internet, the
  precondition is still someone able to place a link by other means (SFE makes none). `ReadOnly` should be the
  advice for an internet server, and part of B2's exposure check.
- **A2, Windows service as Local System:** on an internet server, whatever goes wrong in SFE or ffmpeg is SYSTEM. For
  the internet, the Docker image (not root) or a systemd unit with the hardening lines is the set-up to recommend;
  the `NT SERVICE\SFE` account for new installs is still to do.
- **ffmpeg:** native decoders on files of strangers (uploads), limited to real media formats and local files (A4).
  Keeping it current is the remaining defence: B11's image rebuild (done, 2.5), and a line in the exposure check when
  the ffmpeg found is older than a year (done, 1.3).
- **Status:** A1 fixed for new installs (6.3), proposed to the others; A2 open by decision (D9: the Docker image or
  systemd is the internet set-up, documented); ffmpeg kept current by the weekly image rebuild and told when old.
- **First audit #9:** the picture editor still holds up to 200 MB per upload in memory (one at a time per caller).
  **Fixed** 2026-12-01 (plan 6.2): spooled to a file of the work folder.

## The rest of the review (plan phase 3)

Each area read as above (a visitor, a guest, an account of another space, an account with few rights), its
security tests run. Findings continue the numbering; what was sound is said per area.

### 3.1 Uploads, file jobs, the text and picture editors, trash and versions (2026-12-01)

- **Read:** `UploadEndpoints`, `Uploads` (per space), `FileEndpoints` (jobs, trash), `FileJobAccess`,
  `TextEndpoints`, `EditorEndpoints`, `VersionEndpoints`. **Run:** `EditorTests`, `FileJobRouteTests`,
  `FileJobsTests`, `PreviousVersionsTests`, `TextRouteTests`, `TrashRouteTests`, `TrashTests`, `UploadRouteTests`,
  `UploadsTests`, `VersionRouteTests` (135 passed).
- **Sound:** uploads and file jobs live in each space's own container (ids never cross spaces); an upload is its
  owner's only (`Mine`: account, `files.upload`), 200 per owner, free-space margin, swept; chunks limited in size and
  rate. A job re-reads the caller's rights as it runs (revoked rights stop it), refuses the server's files and, with
  `ReadOnly` links, places behind links. Versions are found in the space's trash by id and need `files.view` at their
  file (download: `files.download`); restoring needs the rights of saving over it. Trash entries are shown to who
  deleted them, to who may delete where they were, folders with rules only to who manages access; restore and purge
  need the right where the item was, and refuse writes behind read-only links. Saves of text and pictures check the
  Replace rule and the folder rules.

### B13 — Guests' file jobs would be every guest's (none today: latent)

- A file job (move, copy, extract, compress) remembers its owner as the account id: `null` for a visitor without an
  account. `GetJob`, `AnswerJob` and `CancelJob` compare `job.OwnerId == User?.Id`: `null == null`, so **any guest
  can read, answer the questions of, or cancel any other guest's job** by its small integer id (the list is empty
  for guests: `ListJobs` uses -1). Guests share one group, so the paths shown are ones they may see anyway; the harm
  is one visitor stopping or steering another's job.
- **Status: fixed** (2026-12-01, plan 3.1a): `FileEndpoints.IsOwner` needs an account; `FileJobRouteTests` pins the
  four rights as never a guest's.

### 3.2 Archives and search (2026-12-01)

- **Read:** `ExploreEndpoints`, `ArchiveCatalogs`, `ArchiveBuildGate`, `ArchiveExtractor`, `ExtractLimits`,
  `ArchiveEntryNames`, the archive notes; `SearchQuery`, `SearchPredicateBuilder`, `FileSearchService`, the routes
  that search (library, tags, connections). **Run:** the archive, explore, extract, compress, zip writer and search
  tests (649 passed, 6 skipped: SQL Server).
- **Sound:** every entry's data goes through `DeclaredSizeStream` (a directory that lies can't make a bomb), the
  ratio limit, depth and name limits, links never made, entries never written over; catalogs built through a gate
  shared by every library, queued, a per-caller limit, the routes rate-limited (`unlock`, `media`, `search`) and
  folder-scoped. Search: no SQL from input (`LIKE` with escaped parameters), every query filtered by folder rules
  (`WhereVisible`, tags too), cursors and counts bounded (`CountLimit`).

### B14 — A search's terms are not bounded (Low–Medium)

- `SearchQuery.Parse` takes any number of terms and groups (`a b c`, `a,b,c`): each is one more `LIKE '%term%'` of
  every file, in one statement. A query of a few hundred terms costs a few hundred searches; with the `search` limit
  (240 a minute per caller) one caller keeps the database busy. Search needs only `files.browse`, which **guests may
  hold**: in a space open to guests, anyone on the internet can.
- **Status: fixed** (2026-12-01, plan 3.2a): `SearchQuery.MaxTerms` / `MaxLength` in `Parse`
  (`SearchTooLargeException`), `SearchProblems` answers 400 for every route and logs nothing.

### 3.3 Connections behind the policy, transfers and sync (2026-12-01)

- **Read:** `ConnectionSignInEndpoints`, `ConnectionPreviewEndpoints`, `WebDavApi` (redirects), `RemotePaths`,
  `LibraryTransferEndpoint` (names), `SpooledUploads`, `ScheduledSyncRuns`, the provider notes. **Run:** every
  connection, provider, transfer, sync, outbound and remote-index test (808 passed, 28 skipped: live servers, SQL
  Server).
- **Sound:** names that come from a provider are checked as typed ones before anything is written to the library
  (`FileNames.Check`, the work folder's name) and refused in remote paths (`.`, `..`, `\`, control characters);
  WebDAV follows one redirect only to the same server's folder address (credentials never go to another host);
  Google Drive and Dropbox talk to fixed hosts, FTP's passive data only to the control address, SFTP keys are pinned;
  spooled uploads check free space and are swept by age; previews and cached content are served only after the
  connection is opened with the caller's rights. A scheduled sync run is a request of its owner built at run time:
  an owner gone, turned off, out of the space or without `sync.manage` is a failed run saying why.
- **Answer for plan step 6.1:** failed sign-ins to a provider are **not** limited: `authorize` / `authorize/complete`
  carry no rate limit, so an account allowed to make connections can try passwords against any public WebDAV, SFTP
  or FTP server through SFE as fast as the provider answers. Part of B8; 6.1 adds the limit.
- Seen, not a finding: on a server switched from External to Local, a non-administrator's scheduled sync keeps
  running as them (they made it while allowed; they can no longer see it). Left as is.

### 3.4 Accounts, settings, logs, tasks, tags (2026-12-01)

- **Read:** `AccessEndpoints` (users, groups), `AccessService.UpdateUserAsync`, `SettingsEndpoints` (levels),
  `LogEndpoints`, `TaskEndpoints`, `TaskRights`, `TenantEndpoints`. **Run:** access, settings, log, task, tenant,
  tag, group, rights and folder-access tests (502 passed).
- **Sound:** a space administrator changes only accounts that belong to their space alone; for an account shared
  with another space or a server administrator, only its groups in this space (name, password, status, kind kept);
  `IsServerAdmin` changes only with the server right `server.users`; the last server administrator can't be
  removed or turned off; a change of password, status or kind renews the stamp (sessions and links end). Settings:
  the server level needs a server administrator, locks are kept. Logs: a space's entries only, all of them for a
  server administrator. Tasks: space rights, never a guest's, Administrators' by default. Spaces: `tenants.manage`.
- No finding.

### 3.5 The web client (2026-12-01)

- **Read:** the viewers' setup (PDF, EPUB, Markdown, CSV, JSON, subtitles, the Flash frame), `window.open` calls,
  greps for HTML sinks, the libraries' versions. **Run:** the whole client suite (1 658 passed) and, in 2.2, the
  viewers' and video e2e specs on Chromium and WebKit.
- **Sound:** no `innerHTML`, `outerHTML`, `insertAdjacentHTML`, `srcdoc` nor `bypassSecurityTrust…` anywhere in the
  app; Markdown goes through markdown-it without HTML and DOMPurify; EPUB chapters in frames without scripts; PDF.js
  6.x (after the 2024 font-matrix hole) under a policy without `eval`; CSV, JSON and subtitles rendered as text by
  Angular's bindings; the Flash movie in a frame of no origin. `window.open` only with `noopener`, to addresses the
  server built (a provider's sign-in page) or the app's own. Links bound from data go through Angular's URL
  sanitizer.
- Seen, not a finding: the notification centre keeps toasts' texts (file names) in the browser's storage per account
  (200, 30 days): readable by whoever uses that browser profile, as its history is. Signing out leaves them; the user
  docs say so ("Each browser keeps its own", [browsing](../../../docs/user-guide/browsing.md)).
- No finding.

## Attacked from outside (plan 7.1, 2026-12-01)

[security-check](../../tools/security-check/README.md): the Docker image of this checkout behind the documented nginx
block, set up as the checklist says, attacked from another container. **32 checks, all passed**: anonymous routes
refused (401), the setup and the installation page closed, no version nor hosting told; http redirected, every header
on pages and errors (HSTS, CSP, nosniff, frame, referrer, COOP, CORP, Permissions-Policy), a foreign `Host` refused;
the cookie Secure, HttpOnly and SameSite, a cross-site POST refused, no CORS granted; a sign-in flood waits, a spoofed
`X-Forwarded-For` spreads nothing, the owner still signs in from elsewhere. No new finding.

Public links (2026-12-06, `shares.sh`): **86 checks, all passed** (the 32 above and 54 on the guests' routes: pass
cookie flags and path, headers, ids without or with another pass, 9 paths out of the link on 4 routes, downloads off,
password guessing, the owner disabled then enabled, 21 made-up links). No finding.

## Checklist for the server going online now

What the owner sets, written before the fixes and still true (all in [docs/installation.md](../../../docs/installation.md)
and [docs/configuration.md](../../../docs/configuration.md)):

- An https reverse proxy in front, passing `Host`, `X-Forwarded-For` and `X-Forwarded-Proto` (B1); SFE's own port
  not reachable from outside (listen on localhost, or the firewall; Docker: `127.0.0.1:8080:8080`).
- `Sfe:Security:RequireHttps` = `true`; `AllowedHosts` = the public name (and `localhost`).
- `Sfe:Security:TrustedProxies` when the proxy is on another computer or in another container.
- `Sfe:Mode` = `External` set in the configuration (not chosen on the page), so the setup never skips the code.
- `Sfe:Security:AnonymousGuests` = `false` unless a space is meant to be public; then check the Guests group's
  rights and folder rules of that space.
- `Sfe:Security:LinksOutsideLibrary` = `ReadOnly`.
- `Sfe:Security:MinimumPasswordLength` = 12 or more; long, unique passwords for administrators; a day-to-day account
  without administration for ordinary use.
- Connections: leave the rights with Administrators; `Sfe:Connections:AllowPrivateAddresses` off; `Enabled` false
  when unused.
- Access tokens: off (`Sfe:Security:AccessTokens:Enabled`) when unused; otherwise short lives and few rights.
- Public links (2026-12-06): `shares.enabled` only in the spaces that need them (off by default), never without
  `RequireHttps`; `files.share` only for the groups that need it; consider `shares.maxDays` and
  `shares.requirePassword` (Administration › Spaces & accounts › Public link settings). The exposure check names the
  spaces and warns without https.
- Run as an unprivileged account (Docker image, or systemd with the hardening lines), never the Windows service as
  Local System on an internet server; `data/` readable by that account only.
- Keep SFE and ffmpeg updated; keep the setup code file (`data/setup-code.txt`) private: it confirms updates and
  opens the installation page to a signed-in server administrator.
- Watch Administration › Logs for "Sign-in refused" lines; back up `data/` (the keys in `data/keys` are not in the
  backup zip).

## For the next audit

- **Public shares** (2026-12-06, epic A1): the first content SFE gives on purpose to people with no account. Review
  the guests' routes `api/v1/shared/*` and the `/share` page against
  [public-shares-security](../features/public-shares-security.md) (token, pass cookie, owner checked per request, path
  scope, throttles, headers), the owner and administrator routes (`me/shares`, `access/shares`), and run
  [security-check](../../tools/security-check/README.md), whose `shares.sh` attacks them through the proxy.
