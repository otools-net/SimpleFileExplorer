# Single sign-on (OpenID Connect)

Status: **F2.1 built, 2026-12-06** (epic [03-protocols-and-sign-in](../development/feature-epic-2026-12/03-protocols-and-sign-in.md));
F2.2 a trusted proxy's header: [proxy-sign-in](proxy-sign-in.md) (§7); F2.3 docs per provider:
[docs/administration/single-sign-on-providers.md](../../../docs/administration/single-sign-on-providers.md). Threats and their answers:
[single-sign-on-security](single-sign-on-security.md). Code: `src/Sfe.Core/Access/SingleSignOn/` (`OidcProvider`,
`OidcClient`, `IdTokens`, `SingleSignOnAccounts`, `ClientSecret`), `Options/Accounts/SingleSignOnOptions.cs`,
`Settings/Models/SingleSignOnSettings.cs`, `Data/Entities/Access/ExternalLogin.cs`;
`src/Sfe.Api/Endpoints/Sessions/SingleSignOnEndpoints.cs` (start, callback),
`Endpoints/Administration/SingleSignOnSetupEndpoints.cs` (status, secret, test), `Security/SignInSteps/PendingSingleSignOns.cs`;
client `admin/single-sign-on/`, `settings/tabs/single-sign-on-settings.ts`, the sign-in page's button. Tests:
`tests/Sfe.Tests/SigningIn/SingleSignOn*Tests.cs` with `Infrastructure/FakeOidcProvider.cs`. User docs:
[docs/administration/single-sign-on.md](../../../docs/administration/single-sign-on.md).

People sign in with an account of an OpenID Connect provider (Authentik, Authelia, Keycloak, Pocket ID, Zitadel,
Google…): authorization code flow with PKCE (OpenID Connect Core 1.0 §3.1, RFC 7636), one provider per server.
Clean room: built from the specifications, RFC 6749/7636/7517/7519, and SFE's own code (connections' OAuth, mail's
secret); no other project's code read.

## 1. Decision: a hand-built code flow, not ASP.NET Core's handler

- `Microsoft.AspNetCore.Authentication.OpenIdConnect` is an authentication scheme configured at start-up: its options
  (authority, client, scopes) are read once and cached with their discovery document, its back channel is its own
  `HttpClient`, its correlation and nonce cookies and its redirect address come from the request (Host header), and it
  signs in to a scheme of its own. SFE's sign-in is its `SfeSession` cookie with session rows, a policy scheme choosing
  bearer or cookie, settings changed on the System page without a restart, and every outbound call through
  `OutboundPolicy`. Fitting the handler would mean reconfiguring a scheme at run time, overriding its redirect address
  and back channel, and converting its principal into an SFE session afterwards: more surface than the flow itself.
- So SFE runs the flow itself (about what connections' OAuth already does: `PendingSignIns`, `ConnectionSignInFlow`),
  and leaves the cryptography to **`Microsoft.IdentityModel.JsonWebTokens`** (MIT; with `…Tokens`, `…Logging`,
  `…Abstractions`): `JsonWebTokenHandler.ValidateTokenAsync` checks the ID token's signature against the provider's
  JWKS (`JsonWebKeySet`), its issuer, audience and lifetime. No hand-written signature checks.
- `IUserDirectory` stays the password interface (`ValidateAsync(name, password)`): a provider never sees a password
  typed into SFE, so it is **not** an `IUserDirectory`. What a directory shares with it is the account side: a row in
  `Users` for an account it created (`Source = "oidc"`), and groups whose `ExternalName` names one of the provider's
  groups following them at each sign-in (`DirectoryGroups.Sync`, taken out of `SignInService.ProvisionAsync` for both).

## 2. Settings (server level, `Sfe:SingleSignOn`, keys `singleSignOn.*`, right `server.settings`)

| Key | Default | Meaning |
|---|---|---|
| `enabled` | false | the sign-in page offers the button; off on new and existing installs |
| `name` | empty | the provider's name on the button ("Sign in with Authentik"); empty: "Sign in with single sign-on" |
| `issuer` | empty | the provider's issuer address (https); discovery at `{issuer}/.well-known/openid-configuration` |
| `clientId` | empty | the client registered at the provider |
| `scopes` | `openid profile email` | asked at sign-in; `openid` always added |
| `groupsClaim` | empty | the claim listing the person's groups (`groups`); empty: groups are not touched |
| `createAccounts` | false | a person with no SFE account gets one at the first sign-in |
| `linkByEmail` | false | a person with no link yet is linked to the one SFE account with the same confirmed address, when the provider says the address is verified (`email_verified: true`) |

- **Private addresses:** the provider is called only at public addresses (`OutboundPolicy`, https only, redirects
  not followed), unless `Sfe:SingleSignOn:AllowPrivateAddresses` is true: **configuration only**, as
  `Sfe:Connections:AllowPrivateAddresses`, since it decides what the server may be made to contact. A provider on
  the home network (Authentik in Docker, a name resolving to `192.168.x.x`) needs it; the docs say so. A Local server
  has no single sign-on, so no exception there.

- **Client secret:** typed apart on the System › Single sign-on page, kept in `sso/client-secret.txt` beside the setup
  code, protected with Data Protection purpose `Sfe.SingleSignOn.v1` (`ClientSecret`, as `MailPassword`); the
  configuration's `Sfe:SingleSignOn:ClientSecret` wins. Never sent back, never in `settings.json` nor backups. No
  secret: a public client (PKCE only, `token_endpoint_auth_method` none).
- **Redirect address:** `{publicAddress}/api/session/sso/callback`, from the server's public address
  (`publicAddress`, System › Start-up), never from the request's Host. Unversioned for good, as connections' OAuth
  callback (`LegacyApiPaths`), since it is registered at the provider. Without a public address single sign-on is
  off (the status says why).
- **`Problem()`** (as mail's): what is missing for it to work, in a sentence (no issuer, no client, no public address,
  Local mode). The values are checked one by one (`Errors()`, every save checks every setting).

## 3. The flow

1. **Start** `GET api/v1/session/sso/start?return=<path>&remember=<bool>` (anonymous, sign-in rate limit), opened by
   the sign-in page's button as a navigation. When the request's host is not the public address's, it first sends
   the browser there once (`hop=1` stops a loop behind a proxy hiding the Host). Then: discovery (cached an hour per
   issuer), a random `state` (32 bytes), `nonce` (32 bytes) and PKCE verifier (S256), kept on the server
   (`PendingSingleSignOns`: 10 minutes, 1000 at most, used once) with the return path and "remember"; the state also
   goes into the cookie `sfe.sso` (HttpOnly, SameSite=Lax, Secure on https, path `/api`, 10 minutes) so that only the
   browser that started the sign-in can end it; 302 to the provider's `authorization_endpoint`.
2. **Callback** `GET /api/session/sso/callback?code&state` (anonymous, sign-in rate limit): the state must be the
   cookie's and a pending one (taken, so used once); then the code is exchanged at `token_endpoint` with the verifier
   (client secret by HTTP Basic, or in the body when the provider only takes `client_secret_post`); the ID token is
   validated (§4); `userinfo_endpoint` is asked with the access token when the provider has one (its `sub` must be the
   ID token's; failures leave the ID token's claims alone); then the account (§5) and the session.
3. **Session:** `SfeSession.SignInAsync` with `SessionOrigin.SingleSignOn`: the claim `sfe:via = sso` (kept by
   renewals). The sign-in is recorded
   as a password sign-in is; no known-device cookie (that is for password throttling). The browser goes to the
   return path: a local path only (`/…`, not `//`, not `/\`, no scheme), else the app's start.
4. **Errors** never show the provider's text to the visitor: the browser goes to `login?sso=<code>` (`refused`,
   `no-account`, `disabled`, `failed`, `expired`, `local-administrators-only`), the sign-in page tells each in a
   sentence; the detail goes to the log (security line with the address).

## 4. ID token checks (`IdTokens`)

Signature (JWKS of the discovery's `jwks_uri`; an unknown `kid` refetches the keys at most every 5 minutes;
`RS256/384/512`, `PS256/384/512`, `ES256/384/512` only: never `none` nor HMAC), `iss` = the discovery document's
issuer (which must equal the configured one, a final `/` aside), `aud` contains the client id and `azp`, when there,
is it, `exp`/`nbf`/`iat` with 2 minutes of clock skew, `nonce` = the pending one, `sub` present (≤ 255). The discovery
document itself: `issuer`, https `authorization_endpoint`, `token_endpoint`, `jwks_uri`, `response_types_supported`
with `code`, and S256 among `code_challenge_methods_supported` when the list is given.

## 5. Accounts (`SingleSignOnAccounts`, table `ExternalLogins`)

- **Table `ExternalLogins`** (accounts database, migration `ExternalLogins` on SQL Server and PostgreSQL, SQLite at
  start): `Id`, `UserId` (cascade), `Source` (`oidc`), `Key` (64 hex: SHA-256 of issuer + LF + subject, unique, so
  case-sensitive subjects compare by bytes on every provider), `Issuer`, `Subject`, `Created`, `LastUsed`. Another
  issuer is another provider: its subjects match nothing linked before.
- **Order:** the link of (issuer, sub) → its account. Else, with `linkByEmail` and `email_verified: true`: the one
  account with that address confirmed in SFE, **never a server administrator** and never two accounts sharing it
  (refused, logged) → linked. Else, with `createAccounts`: a new account, `Source = oidc`, `ExternalId` = the key,
  no password, kind User, its name from `preferred_username`, else the address before `@`, else `user` (control
  characters dropped, 100 characters; `-2`… `-20` added when taken), display name from `name`, address from `email`
  (confirmed when verified). Else refused (`no-account`).
- **At each sign-in:** a disabled account is refused; an `oidc` account's display name and address follow the
  provider's; with `groupsClaim` set, the account's groups having an `ExternalName` follow the claim (an array, or a
  string of names separated by spaces or commas), its other groups untouched; without it, nothing changes. A provider
  never makes anyone a server administrator.
- **Mapping groups** is the group editor's "Directory group" field (`UserGroup.ExternalName`), already there for
  directories: a group of any space names the provider's group whose members belong to it. No mapping table in the
  settings: each space's administrators map their own groups, and LDAP will use the same field.
- **Second step:** a session with `sfe:via = sso` is not asked for SFE's second step (`SecondStepGuard`), whatever
  `RequireSecondStep` says: the provider's own sign-in asks for it. A linked local account signing in with its password
  still needs its second step.
- **Local administrators always keep working:** the password form stays on the sign-in page; nothing turns password
  sign-in off for server administrators; server administrators are never linked by address; Local mode (this computer
  only) offers no single sign-on.
- **An `oidc` account** has no password: no password change, no reset, no recovery (`IsLocal` false, as directory
  accounts); an administrator may disable it, delete it, or change its groups.

## 6. Administration › System › Single sign-on

`GET api/v1/sso` (status: on, problem, where the secret comes from, the redirect address to register),
`PUT`/`DELETE api/v1/sso/secret` (session only), `POST api/v1/sso/test` (the saved settings: discovery fetched again
and checked, keys read, whether a secret is set; the token endpoint is not called, so the provider logs no failed
sign-in; 5 a minute per caller, `RequestLimits.TestSingleSignOn`), all `server.settings`. The page shows the settings tab's fields, the secret field, the address to register at the
provider (copy button) and the **Test** button with each check's result.

## 7. Later steps

- **F2.2 trusted proxy header** (built): [proxy-sign-in](proxy-sign-in.md). `SingleSignOnAccounts.SignInAsync` takes
  `SignInRules` (source, create, link by address, follow groups); `SignInRules.IsProxy` links by name instead of
  address and refuses server administrators.
- **F2.3 docs per provider** (built): `docs/administration/single-sign-on-providers.md`, one page for every provider
  and the forward-auth examples.
- **F4 LDAP:** an `IUserDirectory`, sharing `DirectoryGroups.Sync`. **F3 passkeys** (built,
  [passkeys](passkeys.md)): local accounts only, so SSO accounts and sessions are untouched.
