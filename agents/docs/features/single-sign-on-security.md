# Single sign-on: threats and answers

Status: **built** (F2.1, 2026-12-06). The design: [single-sign-on](single-sign-on.md). Rules it keeps:
[security](../development/security.md). Tests in `tests/Sfe.Tests/SigningIn/SingleSignOnRouteTests` (the flow
against `Infrastructure/FakeOidcProvider`, an in-process provider signing ID tokens with a test RSA key: discovery,
JWKS, token and userinfo endpoints), `SingleSignOnAccountTests` (linking, creating, groups) and
`SingleSignOnSetupTests` (settings, secret, Test) unless the table says otherwise.

| Threat | Answer | Test |
|---|---|---|
| **Login CSRF** (an attacker's code or state brought to a victim's browser, signing the victim in as the attacker) | the state is kept on the server **and** in the HttpOnly `sfe.sso` cookie of the browser that started: a callback whose state isn't that cookie's is refused | a callback with a valid state from another browser (no cookie, another cookie) |
| **Replayed callback** | the pending sign-in is taken at the first callback, whatever its outcome; the code is single-use at the provider too | the same callback twice |
| **Late callback** | pending sign-ins last 10 minutes (`TimeProvider`), the cookie as long | a callback after 11 minutes |
| **Code interception** | PKCE S256 (verifier kept on the server, never in the browser); the client secret when set | the token request carries the verifier; the fake refuses a wrong one |
| **Forged or swapped ID token** | signature checked against the provider's JWKS (`JsonWebTokenHandler`), `none` and HMAC refused; `iss` must be the discovery's issuer, itself the configured one; `aud` must hold the client id (`azp` too when present); `exp`/`nbf` with 2 minutes of skew | a token of another key, of another issuer, for another audience, expired, `alg: none` |
| **Token replay / injection** | the ID token's `nonce` must be the pending sign-in's | a token with another nonce |
| **Mix-up** (a discovery document naming another issuer) | discovery's `issuer` must equal the configured one; the token's `iss` must equal it | a discovery document with another issuer (Test and sign-in) |
| **Open redirect after sign-in** | the return path is local only (`/…`, not `//`, `/\`, a scheme or a control character), else the app's start | `return=//evil.example`, `https://evil.example`, `/\evil` |
| **Redirect address from a forged Host** | built from `publicAddress` only; the start route sends a browser on another host to the public address once (`hop=1`), never elsewhere | a start with a foreign Host goes to the public address |
| **Account takeover by e-mail** | linking only with `linkByEmail` on, `email_verified: true`, the address confirmed in SFE, exactly one account having it, never a server administrator; refusals logged | unverified address, unconfirmed in SFE, two accounts, a server administrator: refused |
| **A provider's subject reused by another provider** | links are keyed by issuer **and** subject (SHA-256): another issuer finds nothing | a link made under one issuer, a sign-in under another |
| **Privilege from claims** | groups only through groups that name a provider group (`ExternalName`); server administrator never from the provider | a `groups` claim naming an unmapped group, a claim `admin: true` |
| **Disabled account** | refused at the callback, and its sessions end as for password accounts (stamp, `SfeSession.ValidateAsync`) | a disabled linked account |
| **Locking administrators out** | the password form always works for local accounts; server administrators are never linked by address; Local mode has no SSO | a server administrator signs in with the password while SSO is on |
| **SSRF through the issuer** | every call through `OutboundPolicy`: https only, no redirects followed, public addresses only unless `Sfe:SingleSignOn:AllowPrivateAddresses` (configuration only); answers read up to 1 MB | `OutboundPolicyTests` (shared); an http issuer refused by the settings (`SingleSignOnSetupTests`) |
| **Floods** | start and callback under the sign-in rate limit (per address); 1000 pending sign-ins at most; Test 5 a minute per caller; discovery cached an hour, keys refetched at most every 5 minutes | the pending limit (`SingleSignOnPartsTests`); the rate limit met by the route tests (each browser of `ATokenFailingAnyCheckSignsNobodyIn` gets its own address) |
| **The client secret leaking** | protected file (Data Protection purpose `Sfe.SingleSignOn.v1`), never sent back nor logged, not in backups; tokens never logged (only the account, the address and why) | the status never holds the secret; a configured secret is said, never shown |
| **Provider text shown to visitors** | the visitor sees a fixed sentence per error code; the provider's `error_description` goes to the log only, cut to 200 characters without control characters | an `error=access_denied` callback |
| **The second step skipped** | by design for SSO sessions (the provider asks for it); a linked local account's password sign-in still asks SFE's | `RequireSecondStep: Everyone` with an SSO session and a password session |

Known limits, said in the user docs: whoever controls the provider (or an account there) controls the linked SFE
accounts; signing out of SFE doesn't sign out of the provider, nor the reverse (no front- or back-channel logout); an
account removed at the provider keeps its SFE sessions until they end or an administrator disables it.

## Proxy sign-in

The design: [proxy-sign-in](proxy-sign-in.md). Tests in `tests/Sfe.Tests/SigningIn/ProxySignInTests` (the flow through
`ApiClients.AddressHeader` as the connection's address) and `ProxySignInSetupTests` (status, settings, matching),
`ExposureCheckTests` for the exposure items.

| Threat | Answer | Test |
|---|---|---|
| **A visitor sends the header** | believed only when the connection's own address is a named trusted proxy; elsewhere the headers are removed and logged (one line per 10 minutes) | a request from another address |
| **Spoofing the proxy with `X-Forwarded-For`** | the peer is read by `ProxyPeer` before `UseForwardedHeaders` replaces it | another address sending `X-Forwarded-For: <proxy>` |
| **A local program sends the header** | loopback trusted only when named in `TrustedProxies` (unlike forwarding) | `TrustedPeers` unit test |
| **A trusted network is too wide** | exposure warning `proxy-sign-in-broad` (wider than /24 or /64), `proxy-sign-in-no-proxy` when none; docs: name the proxy's own address, don't publish SFE's port | `ExposureCheckTests` |
| **Privilege from the header** | a server administrator is never signed in by it (linked, matched by name or kept in a slot); groups only through `ExternalName`; created accounts never server administrators | the administrator's name in the header; a groups header |
| **Someone else signs in at the proxy in the same browser** | a proxy session counts only while the proxy names its person: another name ends it (row removed) and signs the new person in | bob, then carol, then no header |
| **A stolen proxy-session cookie used around the proxy** | without the header from a trusted peer the request is a visitor's | the same browser without the header |
| **Disabled account** | refused at sign-in (and kept slots); existing sessions end by the stamp | a disabled account |
| **Login CSRF / CSRF** | the proxy sets the header, a page can't; non-GET still needs `X-SFE-Request` | – |
| **Tokens and WebDAV confused with the header** | bearer and `/dav` requests skip it | a bearer request naming another person |
| **Session flood from a cookieless client** | one session per person, address and browser for 5 minutes (`ProxySessionSlots`); refusals remembered a minute | three cookieless requests make one row |
| **Header names abused** | `Authorization`, `Cookie`, `Host`, `X-Forwarded-*`, `X-SFE-*`… refused as header names; each used once; values with control characters, repeated or too long ignored | settings refused; a header sent twice |

Known limits, said in the user docs: whoever controls the proxy, or can reach SFE from a trusted address, signs in as
any account that isn't a server administrator; signing out of SFE needs the proxy's sign-out page to sign out there.
