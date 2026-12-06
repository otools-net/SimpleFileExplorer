# Proxy sign-in (a trusted proxy's header)

Status: **F2.2 built, 2026-12-06** (epic [03-protocols-and-sign-in](../development/feature-epic-2026-12/03-protocols-and-sign-in.md)).
Code: `src/Sfe.Api/Security/ProxyHeaders/` (`ProxyPeer`, `ProxySignIn`, `ProxySignIns`, `TrustedPeers`, `ProxyPerson`,
`ProxySessionSlots`, `ProxyRefusals`, `UntrustedHeaderLog`), `Core/Access/SingleSignOn/SignInRules.cs` (shared with
[single-sign-on](single-sign-on.md)), `Options/Accounts/ProxySignInOptions.cs`,
`Settings/Models/ProxySignInSettings.cs`, `Endpoints/Administration/ProxySignInSetupEndpoints.cs`; client
`admin/proxy-sign-in/`, `settings/tabs/proxy-sign-in-settings.ts`, `core/session-actions.ts` (sign-out address). Tests:
`tests/Sfe.Tests/SigningIn/ProxySignIn*Tests.cs`, `ExposureCheckTests`. Threats:
[single-sign-on-security](single-sign-on-security.md#proxy-sign-in). User docs:
[docs/administration/proxy-sign-in.md](../../../docs/administration/proxy-sign-in.md).

A reverse proxy that signs people in (Authelia, Authentik's outpost, forward auth in nginx/Traefik/Caddy) names the
person in a header; SFE believes it from named proxies only. Another way in, not another provider: accounts resolve
through `SingleSignOnAccounts` with `SignInRules.Of(ProxySignInOptions)`.

## Decisions

- **Settings** `proxySignIn.*` (server, `server.settings`, `Sfe:ProxySignIn`): `enabled` (false), `userHeader`
  (`Remote-User`), `emailHeader`, `nameHeader`, `groupsHeader` (empty), `createAccounts` (false), `signOutAddress`.
  Header names: RFC 9110 token characters, not `Authorization`, `Cookie`, `X-Forwarded-*`, `X-SFE-*`…
  (`IsHeaderName`), each used once. **No schema change**: links are `ExternalLogins` rows, `Source = Issuer = "proxy"`.
- **Trust = the connection's own address** in `Sfe:Security:TrustedProxies` (`TrustedPeers`, read at start like the
  forwarding headers). Read by `ProxyPeer` **before `UseForwardedHeaders`**, so `X-Forwarded-For` can't fake it.
  Unlike forwarding, loopback is **not** trusted unless named (any local program could send the header). From any
  other address the configured headers are removed from the request; `UntrustedHeaderLog` writes one security line,
  then at most one per 10 minutes with the count. Nothing at all while off or in Local mode.
- **Accounts:** the link (key = SHA-256 of `proxy` + LF + the name **lower-cased**) → else the account of that name
  (`UserName` ignores case on every database), linked, unless a server administrator or already linked to another
  proxy name → else created when `createAccounts` (`Source = proxy`, no password, never server administrator) → else
  refused. **A server administrator is never signed in by the header**, linked or not (checked at every sign-in and
  in `ProxySignIns.KeptAsync`). A `proxy` account's display name and address follow the headers **only when sent**
  (an e-mail header's address counts as confirmed: the proxy is trusted like a provider's `email_verified`).
- **Session = SFE's cookie session**, `sfe:via = proxy:<key>` (`SessionOrigin.Proxy`), not persistent (ends with the
  browser), kept by `RenewAsync` (the claim is copied). `ProxySignIn` middleware (after authentication):
  no session → sign in; proxy session, same key → nothing (one hash); proxy session, other key → `EndAsync` (row
  ended, logged) and sign the new person in; **a password or SSO session is left alone** whoever the header names
  (local administrators keep working behind the proxy); proxy session on a request **without** the person (off,
  untrusted peer, header missing) → that request runs as a visitor (`context.User` emptied), the cookie kept: a stolen
  cookie is useless without the proxy, and paths the proxy bypasses don't sign anyone out.
- **Not for tokens nor WebDAV:** bearer requests and `/dav` skip the middleware (browser sessions only). CSRF rules are
  the cookie session's (`X-SFE-Request` on non-GET).
- **Second step skipped** like SSO sessions (`SecondStepGuard` checks `ProxyKey()`). `PasswordChangeGuard` unchanged.
- **Scale:** a person with a cookie costs a hash per request. Cookieless clients and a page's first parallel requests
  reuse one row: `ProxySessionSlots` (person + address key + browser name → user and row, 5 minutes, 1000 at most)
  skips the account lookup (cached `GetSessionUserAsync` + `IsLiveAsync`). Refusals are remembered a minute or until
  `AccessChanges.Version` moves (`ProxyRefusals`, 1000 at most), logged once each. Groups follow at each real lookup,
  so at most every 5 minutes per browser.
- **Sign out:** `POST session/logout` of a proxy session answers `SessionInfo.SignOutAddress` (the setting); the client
  goes there (`window.location.assign`), else `/login`, where the proxy signs the person in again.
- **Status** `GET api/v1/proxy-sign-in` (`server.settings`): on/problem, trusted proxies and the broad ones, and what
  the caller's own request showed (`ProxyPeer` keeps the connection's address for this path only; the person read
  from a trusted peer even while off). The page's "This page's request" block shows it, with **Check again**.
- **Exposure** (External, when on): `proxy-sign-in-on` (notice, detail = user header), `proxy-sign-in-no-proxy`
  (warning: nothing trusted), `proxy-sign-in-broad` (warning: an IPv4 network wider than /24 or IPv6 wider than /64,
  detail = those). The client links them to System › Proxy sign-in.

## Gotchas

- Tests set the peer with `ApiClients.AddressHeader`; a second "browser" behind the same proxy needs its own
  `X-Forwarded-For` (else the slot of the first is reused and groups aren't read again).
- `GET session` with a bearer is session-only (403): use `config` to show a token request ignores the header.
