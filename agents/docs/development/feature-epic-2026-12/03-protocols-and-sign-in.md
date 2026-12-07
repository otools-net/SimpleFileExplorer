# 3. Protocols, sign-in and administration

Research items F1, E8, F2, F3, F4, F5, F7, F8 ([research](../feature-research-2026-12.md)). Built from public
specifications (WebDAV RFC 4918, OpenID Connect, WebAuthn, LDAP, Prometheus text format); Nextcloud, Seafile and
Jellyfin code is not read ([clean-room](../clean-room.md)). Every step also follows the list in the
[README](README.md). F6 (more connection providers) is at the end.

## F1. WebDAV server for the libraries — L

- [x] **F1.0 Design note** `agents/docs/features/webdav-server.md`: route `/dav/{space}/`, methods and their mapping
  to existing services, auth by access tokens as basic-auth passwords ("app passwords"), how rights and folder rules
  apply (`FolderPolicy`), streaming PROPFIND, LOCK model, a setting to turn it on (off by default), clients to test.
  Done 2026-12-06 ([webdav-server](../../features/webdav-server.md), threats in
  [webdav-server-security](../../features/webdav-server-security.md)); owner's answers recorded at its end. **The
  note's steps replace F1.1–F1.4 below where they differ** (rate limits, logs, exposure items and token presets move
  into F1.1).
- [x] **F1.1 Read-only.** Done 2026-12-06 (`fba37b8a`, `15030164`): `/dav/{slug}/` OPTIONS, PROPFIND 0/1 streamed (a
  synchronous `XmlWriter` into a buffer flushed every 200 items), GET/HEAD with ranges and ETags, `/dav/` lists the
  spaces reached; Basic/Bearer through `TokenCheck` shared with the API; addresses read from `RawTarget`;
  `X-Forwarded-Prefix` only from a known proxy (`DavPeer` before `UseForwardedHeaders`); WebDAV `OPTIONS` answered
  everywhere but `/api`; a space reached without `files.webdav` → 403, every other refusal the same 404; writes 405
  until F1.2; `webdav-check/sfe.sh` (rclone in Docker). Left: Windows `net use` over https by the owner. (Original:) OPTIONS, PROPFIND depth 0/1 (streamed, never buffered; depth infinity refused), GET/HEAD
  with ranges; the existing WebDAV *client* code as the first test client; a check tool in `agents/tools/` driving
  `rclone` or `curl` (and Windows' WebClient by hand).
- [x] **F1.2 Writes.** Done 2026-12-06 (`1f5f42a9`…`87a72c81`): PUT into a partial file; overwrite moves the old file
  into the trash as a version (one per space, token and path per 15 min, in memory), else `File.Replace`;
  `ContentSwaps` shared with the editors; MOVE/COPY through `FileJobs.RunAsync` with `NewName` (`[JsonIgnore]`: not in
  the API) and `ConflictChoice.Skip`; another host/space as destination 502; widening moves logged as security
  warnings; PROPPATCH dates only (all or nothing); Finder files discarded per `webDav.macMetadata`; scans waited 30 s
  then 503; `dav-put` 4 at once per caller then 503 after 2 minutes (the design's queue of 32 bent). Whole
  `FileStoreContract` passes through `WebDavProvider`; `sfe.sh` syncs both ways. Left: a 207 for items a folder copy
  skipped; Windows 50 MB limit and client recordings (F1.3). (Original:) PUT streamed through the partial-file mechanism, MKCOL, DELETE to trash, MOVE/COPY through
  file jobs (so undo, versions and rules still apply), `Overwrite` header, PROPPATCH accepted for times only.
- [x] **F1.3 Locks.** LOCK/UNLOCK (class 2) in memory with timeouts, enough for Office, Finder and Windows; tests per
  client quirk. Rate limits; audit lines.
  Done 2026-12-06 (`d3978591`…`3bb49b16`): step 0 first, the OpenAPI baseline writer normalises `\r\n` to `\n`
  (`OpenApiDocuments.Normalise`, test `TheCommittedBaselineHoldsNoCrLf`); `DAV: 1, 2`, exclusive/shared locks,
  depth 0/infinity, timeout capped by `webDav.lockMinutes` (1–1440, default 60); only the lock's own account unlocks
  (not even administrators: it times out); the space's top can't be locked; LOCK needs `files.upload`; `If` checked
  on every write (412/423/400); locks in memory per space (1 000 per account, 10 000 per space, swept at most each
  minute on requests), lost at restart, ignored by the web app; `supportedlock`/`lockdiscovery` also in `allprop`
  (+~230 bytes per entry against WebClient's 1 MB listing limit). davfs2 1.7.3 recorded and replayed; Windows,
  Office, Finder sequences written from published behaviour. Trap: a proxy rewriting `Host` breaks tagged `If` and
  `Destination`. Left: `net use` over https and a real Mac (owner), a lock list in the web app, KOReader's sequence.
  **For F1.4:** per-client lines (Office/Explorer lock before saving, Finder mounts read-write, davfs2 locks every
  write), the setting, who unlocks, proxies must pass LOCK/UNLOCK and keep `Host`; next security audit: a lock line.
- [x] **F1.4 Docs and help pages** per client (Windows: https and the 50 MB WebClient limit; macOS Finder; Linux;
  Infuse, VLC, nPlayer, KOReader, FolderSync, PhotoSync) with screenshots.
  Done 2026-12-06 (`0185a3b3`): `docs/user-guide/network-drive.md` (per client, Windows registry limits, locks),
  proxy lines in `internet.md#the-network-drive-webdav`, the Network drive group in `file-management.md`, scene
  `network-drive`, the token sheet's **How to connect**. Left: `proxy-check` with WebDAV (its SFE runs in Local mode,
  which refuses `/dav` through a proxy: needs External mode), third-party app steps written from general knowledge
  (owner to check menu names and take client screenshots on real devices).

## E8. Phone backup through standard apps — S, after F1

- [x] **E8.1 "Phones" help page**: PhotoSync, FolderSync, Möbius Sync set up against WebDAV with an access token and
  the home folder as target, screenshots. Optional per-account "camera uploads" folder; date sorting later via D6.
  Done 2026-12-06 (`0185a3b3`): `docs/user-guide/phone-backup.md`. Möbius Sync is a Syncthing client (no WebDAV):
  documented as "run Syncthing into a library folder". Left: the per-account camera uploads folder.

## F2. Single sign-on (OIDC) and proxy sign-in — M

- [x] **F2.1 OIDC.** A second `IUserDirectory` with ASP.NET Core's OpenID Connect handler; settings on the System
  page (issuer, client id/secret stored like connection secrets, scopes, group claim) with a Test button; accounts
  created or linked on first sign-in (linking by confirmed e-mail only when allowed); groups mapped from claims; the
  second step left to the provider. A local administrator always keeps working. Tests with a fake OIDC server.
  Done 2026-12-06 ([single-sign-on](../../features/single-sign-on.md), threats in
  [single-sign-on-security](../../features/single-sign-on-security.md); accounts migration `ExternalLogins`):
  **hand-built code flow + PKCE**, not ASP.NET's handler (it is fixed at start-up, takes the Host header, own HTTP
  client and scheme); ID tokens checked by `Microsoft.IdentityModel.JsonWebTokens` 8.23.0 (MIT), asymmetric
  algorithms only; **not an `IUserDirectory`** (no password): accounts `Source = "oidc"`, groups through
  `DirectoryGroups.SyncAsync` and each group's Directory group field (`ExternalName`), never server administrator;
  links keyed by SHA-256 of issuer + subject; e-mail linking needs the setting, `email_verified`, a confirmed address,
  exactly one account, never a server administrator; SSO sessions skip SFE's second step (`sfe:via=sso`); redirect
  only from `publicAddress` (none → not set up); off in Local mode; private provider addresses only by configuration
  (`Sfe:SingleSignOn:AllowPrivateAddresses`); Test reads discovery + keys only. Each SSO sign-in costs 2 of the 10
  sign-in requests per minute per address. Left: e2e (needs a provider in Docker), an exposure item.
  Note: `measure.mjs --check` lists over-limit files on edge not touched here (FolderTreeRouteTests, DavWorld…).
- [x] **F2.2 Trusted proxy header.** A header naming the user, accepted only from `TrustedProxies`; off by default;
  security audit item; docs for Authelia/Authentik.
- [x] **F2.3 Docs** per provider (Authentik, Authelia, Keycloak, Pocket ID, Zitadel, Google).

F2.2–F2.3 done 2026-12-06 ([proxy-sign-in](../../features/proxy-sign-in.md); `09086ab5`, no migration, no new
dependency): settings `proxySignIn.*` (off; `Remote-User`; `Authorization`, `Cookie`, `Host`, `X-Forwarded-*`,
`X-SFE-*` refused as names); trust **only from the connection's own address** in `Sfe:Security:TrustedProxies`,
read by `ProxyPeer` before `UseForwardedHeaders` (loopback only when named), headers stripped and logged (once per
10 min) elsewhere; links are `ExternalLogins` rows with source `proxy`; existing account linked **by name** or
created (`createAccounts`, off), never a server administrator; e-mail from the header counts as confirmed; session
`sfe:via=proxy:<key>` follows the proxy's person (switch on change, visitor without header), password/SSO sessions
kept, tokens and WebDAV untouched, no second step; one session reused 5 min for cookie-less parallel requests;
`signOutAddress`; status route `GET proxy-sign-in`; exposure items `proxy-sign-in-on/-no-proxy/-broad` (wider than
/24 or /64). F2.3: `docs/administration/single-sign-on-providers.md` (six providers, forward auth for nginx,
Traefik, Caddy; examples **unchecked**: owner to try against real providers). Left: a `proxy-check` scenario, e2e.
Trap at merge: the branch sat on pre-rewrite commits; moved by `rebase --onto edge <commit>~1`.

## F3. Passkeys — S/M

- [x] **F3.1** `Passkeys` table (credential id, public key, counter, name, created, last used) in the accounts
  database; WebAuthn ceremonies with the .NET 10 Identity APIs (or a small MIT library); My account: add, rename,
  remove; sign in with a passkey, or as the second step. https or localhost only (say so on the page). e2e with a
  virtual authenticator (Playwright CDP).
  Done 2026-12-06 ([passkeys](../../features/passkeys.md); `403a03f0`, accounts migration `Passkeys`, no
  dependency): **hand-built WebAuthn** on `System.Security.Cryptography` (own CBOR reader, ES256/RS256, attestation
  `none`; no EdDSA) — SFE has no Identity account model, Fido2NetLib brings far more and NuGet is blocked here; RP ID
  and origin from `publicAddress` (http only for localhost, no IP addresses); a passkey is also a **second step**
  (`SecondStepWays`: TOTP or passkey; meets `RequireSecondStep`), passwordless sign-in requires user verification;
  the administrator's reset and console recovery remove TOTP and passkeys; local accounts only (directory, SSO,
  proxy accounts sign in at their source); adding/removing needs the password again, renaming nothing; challenges
  32 bytes, single use, 5 min, ≤ 1000 waiting, bound to the session or an HttpOnly SameSite=Strict `sfe.passkey`
  cookie; counter must grow, 0 always accepted (synced), a drop to 0 logged; ceremonies under the sign-in limit (2 of
  10 per minute); ≤ 20 per account; right `account.password`; the sign-in button only when some account has one.
  Reviewed at merge: type, challenge, exact origin, no cross-origin, RP ID hash (fixed time), UP/UV, signature over
  authData ‖ SHA-256(clientData), second-step passkey must be the pending account's. Left: conditional UI (it would
  spend the sign-in limit on every page load); e2e on WebKit (no virtual authenticator).

## F4. LDAP / Active Directory — M

- [ ] **F4.1** A third `IUserDirectory` (System.DirectoryServices.Protocols): bind + search, groups synced at sign-in,
  StartTLS/LDAPS; settings with Test; tests against a container (OpenLDAP or lldap) in a check tool.

## F5. Quotas — M

- [x] **F5.1 Usage.** Usage per account (by owner of uploads? or per home folder: decide and write it down), kept up
  to date by uploads, moves and deletes, with a recount task from the index sizes.
- [x] **F5.2 Limits.** Checked when an upload starts and as chunks arrive (and WebDAV PUT); shown on the storage bar
  and in the account editor. Docs.

F5 done 2026-12-07 ([quotas](../../features/quotas.md); `b850b0a2`…`ff7e05a1`, accounts migration `StorageQuotas`:
a table and `Tenants.DefaultQuotaMegabytes`): **usage per home folder** (bytes the index has below each account's
home folder; files have no owner in SFE), kept per account and space, held in memory; every folder SFE changes marks
the home folders it touches, counted again 2 s after the last change (30 s at most) by a worker per space (one `SUM`
each, never during a request), writes added at once until then; scans count again what they went over; **Count
again** for administrators. Only the home folder counts; whoever writes into it is counted (administrators, drop
guests); nested home folders count for both; the trash doesn't count; an account with a limit can't change its home
folder (409 `quota-home`). Limits: a space default plus each account's own (null = default, 0 = none); checked at
upload start under one lock per space (unfinished uploads count whole) and per chunk, WebDAV PUT (quota properties
reported), copies, moves, extractions, zips, transfers, editor saves; 507 with the room left. No new right
(`tenant.members`; users `GET me/quota`). Storage bar orange at 85 %, red at 95 %. Left: restores and renames not
checked; no "nearly full" warning. Seen: in e2e, a new member of the Administrators group had no upload button (the
spec uses a server administrator instead) — to look into.

## F7. Webhooks — S/M

- [x] **F7.1** `Webhooks` table (space, URL, events, secret, enabled); signed JSON payloads (HMAC-SHA256 header),
  retries with back-off in the task system; outbound limits as connections (`AllowedHosts`, `OutboundPolicy`, no
  private addresses unless allowed); events: files added, scan/sync ended, task failed, sign-in from a new place.
  Admin page with a "Send test" button and the last deliveries. Docs with Home Assistant, ntfy, Gotify, n8n.
  Done 2026-12-07 ([webhooks](../../features/webhooks.md); `ab3ecf17`…`333e87dd`, accounts migration `Webhooks`:
  `Webhooks`, `WebhookDeliveries`): right `webhooks.manage` (rev 24, Administrators; Background tasks › Webhooks);
  **Standard Webhooks** wire format (`webhook-id`, `webhook-timestamp`, `webhook-signature` = `v1,` + HMAC-SHA256 over
  `{id}.{timestamp}.{body}`, secret `whsec_` + 32 bytes); an **outbox** in the accounts DB sent by a root
  `WebhookWorker` (survives restarts); retries 30 s, 2 min, 10 min, 1 h, 4 h (timeouts 15 s, 5xx, 408, 429), other 4xx
  and any redirect given up; off after 15 failures in a row or a 410 (log warning, shown in the list); 50 kept, 100
  waiting, 20 per space, answer bodies never read; sent through `OutboundPolicy` (`AllowedHosts`, private addresses
  refused at save and at connect, no redirects, http only with `AllowPrivateAddresses`: new `OutboundRule.Http`);
  events `files.added` (per scan, or after 30 s of quiet / 5 min for files SFE writes; ≤ 10 paths), `scan.ended`,
  `sync.ended`, `task.failed`; payloads hold only what the creator may see. Left out: sign-in from a new place (SFE
  doesn't detect it), an exposure item; receiver examples unchecked.

## F8. Health and metrics — S

- [x] **F8.1** `/health` (live, ready) for Docker and Kubernetes; Dockerfile `HEALTHCHECK`.
  Done 2026-12-07 ([health-and-metrics](../../features/health-and-metrics.md); `c3abe6ed`): `/health/live` and
  `/health/ready` (ASP.NET Core health checks, outside `/api`, anonymous, one word, no version), ready = the accounts
  database answers within 3 s, kept 5 s; a waiting update is `Degraded` with 200 so the update page stays reachable;
  `Sfe.Api --health [address]` is the Dockerfile's `HEALTHCHECK` (no curl in `runtime-deps`). H1 keeps that line.
- [x] **F8.2** Optional Prometheus `/metrics` through OpenTelemetry's exporter (Apache-2.0): request counts, task
  queue lengths, scan rates, cache sizes; off by default, behind a token or local only. Docs.
  Done 2026-12-07 (`5567c75e`, `2871586a`; no dependency): SFE's own Prometheus text exporter (the OpenTelemetry
  one is still 1.21.0-beta.1); off by default, configuration only; a Bearer token of ≥ 16 characters, or this
  computer only and never through a proxy; memory-only reads, no thumbnail/trickplay cache sizes; exposure notice
  `metrics-token`; security-check covers it and takes `SFE_CHECK_IMAGE`.

## H1. Docker image on a newer base — S/M

Owner, 2026-12-06: SFE's image (`Dockerfile`, `mcr.microsoft.com/dotnet/runtime-deps:10.0`, Ubuntu 24.04) ships
ffmpeg 6.1.1 (2023, from Ubuntu's universe: security fixes not guaranteed), which trips SFE's own `old-ffmpeg`
exposure notice and can't open HEIF (B7.1 works around it). Move the image to a newer base whose packaged ffmpeg is
current and kept patched by the distro's updates; no pinned static build.

- [x] **H1.1 Choose the base.** Check which .NET 10 `runtime-deps` tags Microsoft publishes (e.g. Ubuntu 26.04, or
  Debian 13) and the ffmpeg version, support status (main vs universe) and update policy of each; pick one and write
  why in [docker](../../environment/docker.md). Check the arm64 variant too.
  Done 2026-12-07 (`96d9eda1`): `runtime-deps:10.0-resolute` (Ubuntu 26.04 LTS, to 2031), ffmpeg 8.0.1 (universe,
  GPL-2.0+ as before: libx264/x265, no nonfree). No stable Debian .NET 10 runtime-deps image; Alpine 3.24 has ffmpeg
  8.1 but needs a musl build; Azure Linux has no ffmpeg. Universe gets no promised security fixes: the `old-ffmpeg`
  notice returns in 2027 unless Ubuntu updates it.
- [x] **H1.2 Move the image.** Change the runtime stage (and the build stages if they must match), keeping the
  entrypoint, user, volumes, `HEALTHCHECK` (F8) and environment; image size compared before/after.
  Done (`96d9eda1`): only the runtime stage's `FROM` changed; 1.08 → 1.22 GB unpacked, 338 → 379 MB compressed;
  arm64 checked under emulation.
- [x] **H1.3 Checks.** The Docker checks in `agents/tools/` (security-check, proxy-check, webdav-check, the e2e on
  Linux), the ffmpeg-dependent .NET tests inside the image (thumbnails, video, HEIC: compare with B7.1's tile path
  and ffmpeg's own HEIF reader, which may now work), and the exposure page showing no `old-ffmpeg` notice.
  Done (`9f2e9fbf`): proxy-check, security-check (143), webdav-check pass; new `agents/tools/image-ffmpeg-tests/`
  gives the same results on 26.04 as on 24.04; ffmpeg 8.0 reads single HEIF pictures but only a grid's first tile, so
  B7.1's tile path stays; no `old-ffmpeg` notice. e2e on Linux not run (it doesn't use the image).
- [x] **H1.4 Upgrade path and docs.** Existing containers keep their volumes (`/data`, `/database`, `/cache`):
  check an upgrade from the current image with a filled install; `docs/` (Docker install, upgrading) and CHANGELOG.
  Done: new `agents/tools/image-upgrade-check/` from the image before H1 and from ghcr 2.0.0 with a filled install:
  sessions, search, thumbnails, owners kept, healthy. `docs/docker.md` names ffmpeg's licence; upgrading "To 2.1".

## ~~H2. Exposure check for server administrators only~~ — not needed

Owner, 2026-12-06: the report came from a tester signed in with an administrator account. The exposure check is
already for server administrators only (`GET system/exposure` needs `server.settings`; `ExposureCheckComponent`
asks only with that right).

## F6. More connection providers — M each

Each implements `IConnectionProvider`, passes the contract tests
([connection-providers](../../features/connection-providers.md)) and has a check tool in `agents/tools/`.

- [x] **F6.1 S3-compatible** (AWS SDK, Apache-2.0): AWS, Backblaze B2, MinIO, Wasabi, Garage; check tool on MinIO in
  Docker.
  Done 2026-12-07 ([s3-connections](../../features/s3-connections.md); `94501567`, no migration, no dependency): no
  `AWSSDK.S3`: SFE's own SigV4 over `OutboundPolicy` (AWS's documented example as a test; https only, no redirects,
  DTDs refused); folders are prefixes with `name/` markers; listings paged by the service's token; uploads spooled,
  multipart from 64 MB; copies over 5 GB in ranges; folder moves/copies ≤ 1 000 objects, deletes ≤ 10 000, refused
  before anything changes; `agents/tools/s3-check` runs Garage and RustFS behind nginx (MinIO's image is no longer
  published). Left: AWS, B2 and Wasabi by hand (owner).
- [ ] ~~**F6.2 SMB without mounting**~~ not built (owner, 2026-12-05: SMBLibrary is LGPL; mount the share instead).
- [ ] **F6.3 OneDrive** via Microsoft Graph (OAuth like Google Drive).
