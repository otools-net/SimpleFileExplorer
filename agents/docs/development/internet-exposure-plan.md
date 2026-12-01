# Plan: SFE on the open internet (security audit 2026-12)

Source: the third security audit, [security-audit-2026-12.md](security-audit-2026-12.md) (findings B1–B12), asked for
because SFE will be used as a website on the open internet. The findings are cut here into **steps of one session
each**, in order. Delete this plan once its last step is ticked, moving what stays true into
[security.md](security.md) and the feature notes (see [AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

## How to work this plan

- **A session takes the first unticked step** whose dependencies are ticked; steps of one phase may be taken in any
  order unless "after" says otherwise. Tick it **in the commit that does it**, with a few words worth knowing, and
  set the finding's status in the audit note in the same commit.
- A step found too big is split here before starting. A decision taken on the way goes under "Decisions", dated.
- Each step follows the usual rules: tests ([testing](testing.md); a new or changed .NET test also on Linux in WSL),
  changelog lines under `## Unreleased`, user docs with screenshots ([user-docs](user-docs.md)), texts
  ([ui-texts](ui-texts.md), [translations](translations.md)), a right for every new route
  ([rights](../features/rights.md)), a tested migration path on SQLite, SQL Server and PostgreSQL
  ([production-upgrades](production-upgrades.md), [database](database.md)), nothing per request proportional to the
  data ([scale](scale.md)), no external URL ([fully-local](fully-local.md)).
- **Existing installs keep working:** no step turns a protection on silently where it could lock an owner out
  (`RequireHttps`, the second step, `AllowedHosts`): it proposes, or applies to new installs only.
- Each fix adds its rule to "Rules" and its vectors to "Attack vectors to test" in [security.md](security.md).
- Sizes: S (under half a session), M (a session), L (split before starting).

## Progress

### Phase 0: confirm before fixing

- [x] **0.1 The proxy case seen for real** (B1, S–M). Done 2026-12-01: B1 confirmed as written (table under B1),
  1.1 stays. Found besides: Apache never sends `X-Forwarded-Proto` (1.3's "requests arrive as https" can't see it
  behind Apache: 1.5's block adds the header); bare nginx's `localhost` alternates `::1` / `127.0.0.1`. Caddy and
  Traefik need nothing. IIS not checked (not here). The tool runs in about a minute once the image is built
  (~10 min); its SFE is the image of this checkout, so 1.1's rerun uses `--build`.
  Original step: A live check in Docker, `agents/tools/proxy-check/` with its
  README (as the providers' checks: started, checked, stopped; Docker Desktop and WSL stopped afterwards): SFE behind
  nginx with a bare `proxy_pass`, nginx with the three `proxy_set_header` lines, Caddy, Traefik, Apache (with and
  without `ProxyPreserveHost`). For each, from another container: what SFE sees as address, scheme and host; whether
  a Local server answers; whether the cookie is Secure; whether two visitors share a sign-in limit. Write the table
  into the audit note under B1 (it says today "to verify first"). If the bare nginx case does **not** behave as the
  audit says, B1 drops to its documentation part: say so here and skip 1.1.

### Phase 1: the exposure itself (B1, B2) — no stored data

- [x] **1.1 "This computer" refuses what a proxy brought** (B1, S; after 0.1). Done 2026-12-01: `Origin: null`
  (the Flash viewer's frame of no origin, sent with `cross-site`) names no host and passes; an `Origin` that can't
  be read counts as another host. The proxy check gained a browser-like column (a `Referer` of the public name). `LocalVisitor.IsOnThisComputer` also
  answers false when `Origin` or `Referer` names a host that isn't loopback, or `Sec-Fetch-Site` is `cross-site`. A
  request with none of them (curl on the computer) passes as today. Tests in `LocalStartTests` (one per header, the
  setup link, the fast sign-in, Local mode's gate in `RequestGuard`); the proxy check of 0.1 run again. Changelog
  (a fix), [local-start](../features/local-start.md), [server-modes](../features/server-modes.md).
- [x] **1.2 An unannounced proxy is told** (B1, S; after 1.1). Done 2026-12-01: `UnannouncedProxy`, fed by the
  middleware `ExposureNotes` after `UseForwardedHeaders` (every request, not only `/api`); another site's page
  (`Sec-Fetch-Site` other than `same-origin`) is not taken for a proxy. Seen live: the proxy check's bare nginx
  gets the warning, naming `https://sfe.test:8001`; its browser-like visitor is refused there (1.1). A singleton (memory only) notes a request on a
  loopback connection, without forwarding headers, whose `Origin` / `Referer` host isn't loopback: one security
  warning per start naming the host and the lines to add to the proxy. A constant-time check per request, nothing
  kept per visitor. Read by 1.3. Tests with a clock.
- [x] **1.3 The exposure check** (B2, M–L; after 1.2). Done 2026-12-01 in one go (a and b): route
  `api/system/exposure` (`server.settings`, the right of `api/system/info`); ffmpeg's age from its copyright year
  (a notice: distributions patch theirs); a Local server reports only the unannounced proxy; the card is placed by
  the getting-started template (the admin page's files are over the size limits); the checklist item `exposure` is
  added by the route. Its help link points at `installation.md`'s proxy section until 1.5 (`EXPOSURE_HELP`).
  Screenshot `admin-exposure-check.png` (scene `exposure`, last but one: the sighting stays for the run).
  - **a: server.** What the server knows about how it is exposed, as a list of items (id, level, a sentence, the
    setting that fixes it): External mode and a request seen over http from a public address; `RequireHttps` off
    while requests arrive as https; `AllowedHosts` `*` on an External server; the unannounced proxy of 1.2; a space
    open to guests; `LinksOutsideLibrary: Follow`; the Windows service as Local System; ffmpeg older than a year
    (its build date, read once with the version). Kept in memory, computed at start and from flags the pipeline
    sets; a route for server administrators (check the right `api/system/info` uses first, else a new one); log
    lines as security warnings at start. Tests per item.
  - **b: client.** A card on the administration overview and an item of the getting-started checklist
    ([getting-started](../features/getting-started.md)), each line with its link to the setting or the help page of
    1.5; nothing shown when all is well but a quiet "nothing found". Texts, translations, user docs with a
    screenshot (a docs-screenshots scene), e2e quick set plus a spec (the overview shows on phones).
- [x] **1.4 "Use https only" proposed** (B2, S; after 1.3). Done 2026-12-01: not an `EditableSettings` (security
  options never are) but a key of the installation page (setup code + server administrator, lockable by the
  environment); the card's line links there. The check compares with the value since start (`IOptions`). Check first whether `RequireHttps` is an editable setting
  ([settings-new-key](../features/settings-new-key.md)); if not, make it one at the server level (lockable). The
  exposure card offers it once requests arrive as https; it applies after a restart (cookie policy and HSTS are read
  at start): the answer says so. Never set by SFE itself. Test: the saved value survives, the cookie is Secure after
  a restart.
- [x] **1.5 The documentation for going online** (B1, B2, M). Done 2026-12-01: `docs/administration/internet.md`;
  its nginx (8002), Caddy, Traefik and Apache (new 8007) blocks are the proxy check's files, and its fail2ban filter
  is tried by the check with `fail2ban-regex` on SFE's log file (46 of 46 lines). The Docker image's logs are in
  `/data/data/logs`. A host proxy reaches a container from Docker's network: `TrustedProxies` with
  `127.0.0.1:8080:8080`. A page "Putting SFE on the internet" in
  `docs/administration/` (built into the help; linked from the exposure card through `ADMIN_HELP`): the checklist of
  the audit note; a complete, checked block per proxy (nginx, Caddy, Traefik, Apache with
  `RequestHeader set X-Forwarded-Proto "https"`, IIS unchecked), taken from 0.1's
  configurations so they stay true; a CDN in front; a fail2ban filter for the "Sign-in refused" lines; the firewall.
  Point `EXPOSURE_HELP` (`admin/exposure/exposure-texts.ts`) and the user docs' links at the new page.
  `docker-compose.yml`: a "behind a proxy" variant binding `127.0.0.1:8080:8080`, explained in
  [docs/docker.md](../../../docs/docker.md). `docs/installation.md` keeps a short section linking there.
- [x] **1.6 More than one proxy in front** (B1, S). Done 2026-12-01: 1 to 10, else the server doesn't start;
  `ForwardLimitTests` (own class: `AccessTests` is over its size). The docs' CDN section offers both ways (SFE reads
  two hops, or the proxy rewrites from the CDN's header). `Sfe:Security:ForwardLimit` (configuration only, default 1 as
  today) for a CDN before a local proxy, with `TrustedProxies` naming the CDN's ranges; documented in 1.5's page and
  `docs/configuration.md`. Tests: two hops trusted, a spoofed first hop ignored.

### Phase 2: small hardenings — no migration

- [x] **2.1 Version and hosting not told to strangers** (B5, S). Done 2026-12-01: no schema change (empty version,
  null database version, hosting `Other`); the OpenAPI baseline unchanged; the client shows the version before
  sign-in only on the update page, which is told. `VersionDisclosureTests`. `GET migration` and `GET setup` give the version
  and the hosting kind only while an update is due or the setup is open, or with the setup code or a session.
  **Trap:** a field turning nullable may be a break for `Sfe.Client` and the OpenAPI baseline
  ([api-versioning](api-versioning.md)): read the note first; an empty value or an "unknown" word may be the way.
  Check where the client shows the version before sign-in. Tests: an anonymous answer after setup carries neither.
- [x] **2.2 Isolation headers** (B10, S–M). Done 2026-12-01: decided `same-site` on every answer while a data
  server is set. Browser checks: the e2e viewers (PDF, EPUB…), video (full screen) and a Flash movie (new case) on
  Chromium and WebKit; it found the Flash slider too small on phones (fixed) and Flash refused on WebKit by
  `connect-src 'self'` in the opaque frame (pre-existing, fixed apart). Picture-in-picture is not closed by the
  policy; external player links aren't browser loads. `Cross-Origin-Opener-Policy: same-origin`,
  `Cross-Origin-Resource-Policy` (`same-origin`; `cross-origin` on Ruffle's files, which the frame of no origin
  loads; decide for the file routes when a data server is set), `Permissions-Policy` closing camera, microphone,
  geolocation, payment, USB. Checked in a browser ([visual-check](../environment/visual-check.md)): the Flash
  viewer, PDF, EPUB, an external player link, fullscreen video, picture-in-picture. Tests beside `AppPolicyTests`.
- [x] **2.3 Private addresses in other forms** (B7, S). Done 2026-12-01: in a type of its own, `PublicAddresses`
  (`OutboundPolicy.IsPublic` delegates); also `2001:db8::/32`, `64:ff9b:1::/48`, `100::/64`. `ExposureCheckTests`
  now uses `1.1.1.1` as the public visitor (a documentation address no longer is one). `OutboundPolicy.IsPublic` refuses NAT64 `64:ff9b::/96`,
  6to4 `2002::/16`, Teredo `2001::/32` and IPv4-compatible addresses when the IPv4 address they carry isn't public,
  and `192.0.0.0/24`, `198.18.0.0/15`, the documentation nets. Cases in `OutboundPolicyTests`.
- [x] **2.4 Lockout noise** (B4, S). Done 2026-12-01: `SignInThrottle.Failed` takes a factor and `IsCounting`;
  the address counts each lookup once, 4 × `MaxFailedSignIns`; `RecoveryNotices` (other names: once a minute in all,
  with the count left out, so memory stays bounded). Tests: `AccessTokenAuthenticationTests`, `RecoveryNoticesTests`
  (not `SignInLimitTests`: the console box isn't captured, by review). The recovery box is printed only when the code is new (`RequestAsync` tells:
  `New`), repeats logged at most once a minute per name. Wrong access tokens count per address **and** lookup part;
  the address as a whole is blocked only after many different wrong lookups. Tests: `SignInLimitTests`,
  `AccessTokenAuthenticationTests` (a wrong token no longer blocks a right one from the same address).
- [x] **2.5 Dependencies checked in CI** (B11, S). Done 2026-12-01: `dependencies.yml` (weekly, `edge`, manual;
  the dotnet command exits 0 with findings: the output is searched), `image-rebuild.yml` (weekly, from the newest
  `vX.Y.Z` tag, no cache, pull; `latest`, version, `X.Y`). **Not run here:** both commands pass locally; the
  workflows themselves are seen working only once pushed (check the Actions tab after the next push). A workflow run weekly and on `edge`: `dotnet list package
  --vulnerable --include-transitive` and `npm audit --omit=dev`, failing on a finding. The image rebuilt on a
  schedule so its base and ffmpeg follow their fixes (which tags: see "Open questions"). **Cannot be run here:**
  seen working only once pushed; say so in the tick.
- [x] **2.6 Tests found missing by the audit** (S–M). Done 2026-12-01: `AnonymousRouteTests` (23 routes, each with
  its reason), `ServerModeTests.ALocalServersConnectionsAnswerOnlyItsOwnComputer`, `ConnectionLimitTests` (the
  partition made reachable: `RequestLimits.ConnectionsPartition`), `SecretFilesTests` seen passing in WSL (its mode
  tests ran). Left "by review only", none worth a test now: the transfer's memory (needs a provider of millions of
  items), connection secrets in logs / backups / the job view, a token limited in rights using connections, the
  token check's timing, a bearer on `<img>` routes, a token's secret in backups and problem answers, the recovery
  box only for a new code (console). `AnonymousRouteTests`: the list of `AllowAnonymous` routes
  pinned both ways, as `AccessTokenRouteTests` does for session-only routes, so a new one is a choice. Local mode
  with connections (security.md: "not automated"). The per-caller limit `RequestLimits.Connections` and the
  transfer's memory ("by review only"). `SecretFilesTests`' mode tests seen passing in WSL. Any other "by review
  only" line of security.md that a test can cover: list here those left.

### Phase 3: the rest of the review

The audit read the entry of the server, not everything behind it. Each step reads its area as the audit did (what
a visitor, a guest, an account of another space and an account with few rights can reach), runs the area's existing
security tests, writes its findings into the audit note (B13 onward, "Found sound" otherwise) and **adds a step
here for each finding**. May be taken any time after phase 1; before phase 5 is the advice.

- [x] **3.1 Uploads, file jobs, the text and picture editors** (M): `UploadEndpoints`, `Uploads`, `FileJobs`,
  `FileJobAccess`, `TextEndpoints`, `EditorEndpoints`, trash and versions. Done 2026-12-01: one finding, B13 (step
  3.1a); the rest sound (the audit note's "The rest of the review").
  - [x] **3.1a Guests' file jobs** (B13, S). Done 2026-12-01: found latent (guests never hold a job's right), so
    the fix is defensive: `IsOwner` needs an account; the test pins `GuestAllowed` false for the four rights (two
    guests can't make jobs to compare). No changelog line: nothing changes for anyone.
- [x] **3.2 Archives and search** (M): reading, extraction, compression, the explore routes; the search parser and
  its queries (cost of a hostile query, `Visible()` everywhere). Done 2026-12-01: archives sound; B14 found (step
  3.2a).
  - [x] **3.2a A search's terms bounded** (B14, S). Done 2026-12-01: `SearchProblems` (an `IExceptionHandler`,
    quiet through `SuppressDiagnosticsCallback`); the client shows the validation message as the error. `SearchQuery.MaxTerms` (40) and `MaxLength` (1 000) checked in
    `Parse`, a 400 with the reason under `q` from one exception handler for every route; tests; changelog; the
    search syntax page says so.
- [x] **3.3 Connections behind the policy, transfers and sync** (M–L). Done 2026-12-01: no new finding; provider
  sign-ins are not limited (6.1 adds it): each provider's own code (paths, names,
  redirects, answers parsed), uploads kept on disk, the caches, `ScheduledSyncRuns` (who a scheduled run acts as),
  whether failed provider sign-ins are limited (5.1 needs the answer).
- [x] **3.4 Accounts, settings, logs, tasks, tags** (M). Done 2026-12-01: no finding: `AccessEndpoints`, `SettingsEndpoints`, `TenantEndpoints`,
  `LogEndpoints`, `TaskEndpoints`; what a space administrator can do to the server or another space.
- [x] **3.5 The web client** (M). Done 2026-12-01: no finding: the viewers (PDF, EPUB, CSV, JSON, subtitles, Flash frame), links built from data,
  what is kept in the browser, the service of static files.

### Phase 4: passwords and sessions — no migration

- [x] **4.1 Weak passwords refused** (B3, M). Done 2026-12-01: SecLists' `10k-most-common.txt` (MIT, commit in
  `Access/CommonPasswords/README.md`); "the account's own name" is equality, ignoring case (containing it would
  refuse `admin-password`); the setup page's minimum is the administrators'; the sign-in page's notice is a toast
  (no screenshot: it passes). The OpenAPI baseline and the C# client regenerated (`passwordWeak`; the client also
  caught up with 2.1's two route descriptions). A list of the commonest passwords built into the server (a public
  list whose licence allows it: name it in the notes and the licences; a few thousand lines, loaded once), and the
  account's own name: refused on creating an account, changing a password, the setup and the recovery.
  `Sfe:Security:AdministratorMinimumPasswordLength` (default 12) for server administrators and members of an
  Administrators group. Existing passwords keep working: at sign-in (the only moment the password is known) the
  session answer says it is weak (an added field) and the client asks to change it, without forcing. Texts,
  translations, user docs, tests; the exposure check gains nothing here (it can't know the passwords).
- [x] **4.2 Sign out everywhere** (B6, M). Done 2026-12-01: right `account.sessions` (since 18); the e2e case uses
  its own account `pat` (made by the global setup: ending sam's sessions would end the specs' shared one); no new
  screenshot (a button on the existing Password page; the docs' screenshot run is left to 7.2). For oneself on the account page, and for an administrator on another
  account (the rule of who may change whom: as passwords): a new security stamp, as a password change; the caller's
  own session is renewed. The text says what ends with it: sessions, external player and Flash links; access tokens
  stay (they have "revoke all"). Session-only route (`SessionOnlyRoutes`, its test), a right
  ([rights](../features/rights.md)), audit line, tests, user docs with a screenshot, the account page's e2e specs.
- [x] **4.3 The owner's browser is not locked out with the strangers** (B4, M; decision D4). Done 2026-12-01:
  `KnownDevices` (a year, SameSite Strict); a known device's success also clears the account's lock (as any right
  sign-in did). Tests in `KnownDeviceTests` (not `SignInLimitTests`: a class of its own). After a sign-in, a
  long-lived signed cookie names the account ("known device"). A sign-in carrying it is counted apart: the
  account's lock (`AccountLockoutFailures`) and the name + address block made by others don't refuse it; its own
  wrong passwords are counted per device (five, then it waits like anyone). Ended by "sign out everywhere". No
  stored state. Tests in `SignInLimitTests`: locked by others, the device signs in; a copied device cookie guesses
  no faster than the limit; another account's cookie gives nothing. [accounts](../features/accounts.md).

### Phase 5: with migrations

Each step: the SQLite path, a SQL Server and a PostgreSQL migration of the same name, an upgrade test from 2.0, the
whole .NET suite on Linux and on PostgreSQL before the version that carries it.

- [x] **5.1 Share links listed and revoked** (B9, M–L). Done 2026-12-01: rows checked by primary key on each use
  (players' range requests: one indexed lookup each); listing for administrators by route (`GET
  access/users/{id}/share-links`), the editor shows only "Revoke the links it gave"; migrations checked on LocalDB
  (`SqlServerMigrationTests`) and PostgreSQL 18 (`tests.sh`); the docs' screenshot run also refreshed
  `setup-page.png` (12 characters, from 4.1). A row per link given (id, account, space, path, made,
  expires, revoked), its id in the token; `Shared` refuses a revoked one; "Links I gave" with Revoke on the account
  page, all of an account's for its administrators; expired rows removed by an existing sweep, the list paged.
  Links made before carry no id: they work until they expire (7 days at most), then every link has one; tested.
  Flash links: decide in the step (short-lived, tied to the stamp). [external-player](../features/external-player.md).
- [x] **5.2 Sessions as rows** (B6, L: split before starting). a and b done 2026-12-01 (one commit): rows checked
  from memory (`SessionRows`), a 2.0 cookie adopts a row by a ticket rewritten with the claim; the whole suite passed
  with 5.2a (2 791); the Password page's screenshot is left to 7.2's full docs run. c done the same day (migration
  `SessionAddresses`; the notice is a toast per browser, ids in local storage). **a:** table (id, account, made, last use, address,
  browser in a few words), the id in the cookie, sign-out removes the row, a missing row ends the session; the check
  per request from memory, never a query per request, last use written at most every few minutes; cookies made
  before adopt a row at their first use. **b:** the account page lists the sessions with End, administrators see an
  account's; "sign out everywhere" (4.2) removes the rows. **c:** a sign-in from an address the account never used
  is told to its other sessions at their next load ("New sign-in from …, not you? Sign out everywhere").
- [x] **5.3 A second step at sign-in (TOTP)** (B3, L: four sessions; decisions D2, D3).
  - [x] **a: core.** Done 2026-12-01: no package (`Totp`, `Base32`: forty lines each, RFC 6238's vectors pass);
    recovery codes `xxxxx-xxxxx` of a 31-letter alphabet; migrations checked on LocalDB and PostgreSQL 18 (with
    5.2c's). RFC 6238 with a package (`Otp.NET`: check licence and upkeep first; else the forty lines over
    `HMACSHA1`). A table for the secret (protected with the server's keys, as connections' credentials), the last
    time step accepted (a code is never taken twice), ten recovery codes (hashed, each once). Migrations, upgrade
    test, [backups](../features/backups.md): the keys are not in the backup, so a restore without them loses the
    second steps; the way back is 5.3b's.
  - [x] **b: sign-in.** Done 2026-12-01: the account's own routes are here too (`me/second-step`, under
    `account.password`); wrong codes count under the account's name with a suffix, not towards the account's lock
    (a phone's clock off would lock the owner); the client comes with c. A right password of an account with a second step answers "second step" with a short-lived
    ticket instead of the cookie; `POST session/second-step` takes the code or a recovery code, limited and counted
    like passwords (throttle, lock). Ways back: an administrator turns another account's off; the console recovery
    of a server administrator turns it off too (whoever reads the console runs the server). Access tokens and the
    fast sign-in link are not asked (documented; D3). Session-only routes, audit lines, the attack vectors.
  - [x] **c: client.** Done 2026-12-01: QR by `qrcode` (MIT, 1.5.4); the screenshot run caught the CommonJS import
    (fixed) and the code field's missing `type`. Account page: turn on (a QR code drawn locally by an npm package, loaded lazily, and the secret
    as text), confirm with a code, recovery codes shown once, turn off (password and a code). The sign-in page's
    second step. Texts, translations, user docs with screenshots, e2e on phones (sign-in is a phone screen).
  - [x] **d: required.** Done 2026-12-01: configuration only (as every security option), not the installation page;
    the account is taken to a page of its own (`/second-step`), not the administration page (which loads many
    routes the guard refuses); the checklist's "Ready for the internet" doesn't count it. `Sfe:Security:RequireSecondStep` = `None` (default) | `Administrators` | `Everyone`, a server
    setting, lockable: an account without one is led to turn it on right after its password, before anything else.
    The exposure check gains "administrators without a second step" on an External server.

### Phase 6: connections and what was open before

- [x] **6.1 The server as a relay** (B8, S–M; after 3.3). `Sfe:Connections:AllowedHosts` (configuration only: names
  or `*.name`; empty = any, as today) for typed addresses; failed sign-ins to a provider limited per account and
  hour unless 3.3 found a limit; the right's description says what it lets its holder make the server do. Done
  2026-12-01: refusals counted are the routes' 400 and 409 (the flow answers 409 for a sign-in the provider
  refused).
- [x] **6.2 The picture editor no longer holds 200 MB per upload** (first audit #9, M): streamed to a file of the
  work folder, limits unchanged. [picture-editor](../features/picture-editor.md). Done 2026-12-01: `editor/` of the
  work folder, `DeleteOnClose`; the text editor's byte[] save goes through the same stream overload.
- [x] **6.3 Links read-only for new installs** (A1, S–M; D9). New installs get `LinksOutsideLibrary: ReadOnly`
  (written by the setup, so existing installs keep `Follow`); the exposure check keeps proposing it to the others.
  The service account (A2) stays Local System: the audit notes say why. Done 2026-12-01: written only when the
  configuration doesn't set it; read-only links answer 404 to writes (as before with `ReadOnly`).

### Phase 7: closing

- [x] **7.1 The internet set-up attacked for real** (M; after phases 1, 2, 4). `agents/tools/security-check/`: the
  Docker image behind 0.1's nginx, then the vectors of security.md that a script can try from outside (anonymous
  routes, the setup and installation routes after setup, sign-in floods from one and many addresses, a spoofed
  `X-Forwarded-For`, a foreign `Host`, cross-site POSTs, the headers of every kind of answer). Its findings become
  steps here. Done 2026-12-01: 32 checks, all passed, no finding (the flood's last answer may be the rate limit's 429
  with no text; the spoofed-header check waits out the minute first).
- [ ] **7.2 Close** (S). Whole .NET suite on Linux and PostgreSQL, the e2e set; every finding's status in the audit
  note; what stays true moved to security.md and the feature notes; this plan, its index line and its links removed.

## Handover (read first when resuming)

- **2026-12-01:** plan written right after the audit; the owner answered Q1, Q3, Q4, Q5 (D6–D9: everything before
  2.0.0). **0.1–1.5 done** the same day, one commit per step (owner, 2026-12-01). 1.6 too, then 2.3, 2.1, 2.2, 2.4, 2.5, 2.6: phase 2 done. Phase 3 done the same day: B13 (latent) and B14 found and fixed (3.1a, 3.2a).
  Phase 4 done (4.1–4.3), 5.1, 5.2, 5.3 too: phase 5 done; phase 6 done, 7.1 too. Next: 7.2 (closing).
- The readability ratchet (`measure.mjs --check`) still names `InstallationSettings.cs` (+9 lines, 1.4) and
  `api.service.ts` (+1, 1.3): both were already over their limits; phase 4 grew `SessionEndpoints.cs`,
  `AccessService.cs`, `AccessEndpoints.cs`, `RightCatalog.cs`, `api.service.ts` and `reader.css` (all over 400 lines
  before; new code went to new files where it could: `NewPasswords`, `SignOutEverywhereEndpoints`, `RecoveryConsole`);
  splitting them is a refactoring of its own, not done; `exposure-texts.ts` (7 long `$localize` lines)
  and `exposure-check.component.html` (1) came with 1.3; `ApiTests.cs` was over before this plan. The
  baseline was not rewritten.
- 4.1, 4.2 and 4.3 share one commit (their texts, notes and docs touch the same files and were written together).
  A client test (once `formats.spec.ts`) fails now and then and passes on the rerun: seen three times; watch for it.
- Traps known so far: 2.1 and the OpenAPI baseline; 1.4 needs a restart to take effect; 2.5 and the image rebuild
  are only seen working on GitHub; a model change needs two migrations of the same name plus the SQLite path;
  Docker Desktop and WSL are stopped after each live check (little memory here); in Git Bash, docker needs Windows
  paths (`pwd -W`) once `MSYS_NO_PATHCONV` is set; the image's entry point (`/bin/sh`) drops environment variables
  with a dot in their name (pass such settings on the command line); Apache doesn't send `X-Forwarded-Proto`.

## Decisions (defaults taken; the owner may change them)

- **D1 (2026-12-01):** nothing is switched on silently on existing installs (`RequireHttps`, `AllowedHosts`, the
  second step, `LinksOutsideLibrary`): the exposure check proposes.
- **D2:** the second step is TOTP only (works offline, fully local); no SMS, e-mail or passkeys in this plan.
- **D3:** access tokens and the fast sign-in link skip the second step: a token is made by a signed-in account and
  is itself a long secret; the link works once, from this computer, with a token only its starter has.
- **D4:** the lock by failures stays, softened by the known-device cookie (4.3), rather than replaced by growing
  delays: no stored state, and the owner keeps getting in.
- **D5:** the unread areas are reviewed inside this plan (phase 3), not left for a later audit.

- **D6 (owner, 2026-12-01, Q1):** **the whole plan ships before 2.0.0**, migrations included: 2.0.0 (rc.1 waiting)
  is held until 7.2. More release candidates may come between phases.
- **D7 (owner, 2026-12-01, Q5):** the internet server is **the Docker image**: proxies in another container or on the
  host come first in 0.1 and 1.5; 6.3's service account matters less.
- **D8 (owner, 2026-12-01, Q3):** the scheduled rebuild (2.5) **republishes** `latest` and the newest version's tag
  weekly, built from that version's git tag.
- **D9 (owner, 2026-12-01, Q4):** 6.3 is **links only**: new installs get `LinksOutsideLibrary: ReadOnly`; the
  Windows service stays Local System (A2 stays open, documented).

## Open questions for the owner

- **Q2: the second step (5.3)** is the largest item, about four sessions. Default: built, optional per account,
  never required unless the setting says so.
