# Passkeys

Status: **F3.1 built, 2026-12-06** (epic [03-protocols-and-sign-in](../development/feature-epic-2026-12/03-protocols-and-sign-in.md)).
Code: `src/Sfe.Core/Access/Passkeys/` (`WebAuthnChecks`, `CborDecoder`, `CoseKey`, `AuthenticatorData`, `ClientData`,
`SignCounters`, `PasskeyStore`), `Access/TwoStep/SecondStepWays.cs`, `Data/Entities/Access/Passkey.cs`;
`src/Sfe.Api/Endpoints/Sessions/PasskeyEndpoints.cs` (sign-in, second step), `OwnPasskeyEndpoints.cs` (My account),
`PasskeyAssertions.cs`, `PasskeyOptions.cs`, `Security/SignInSteps/` (`PasskeySites`, `PendingPasskeys`,
`PasskeyBrowsers`); client `src/app/account/passkeys/` (`webauthn.ts`, `passkeys.component`, `passkey-sign-in.ts`),
the sign-in page's buttons, `second-step-page`. Tests: `tests/Sfe.Tests/SigningIn/Passkey*Tests.cs` with
`Infrastructure/SoftAuthenticator.cs` (an ES256/RS256 authenticator in software) and `TestCbor.cs`;
`tests/e2e/specs/passkeys.spec.ts` (Chromium's virtual authenticator). User docs:
[my-account › Passkeys](../../../docs/administration/my-account.md#passkeys),
[signing-in](../../../docs/user-guide/signing-in.md).

Clean room: built from W3C WebAuthn Level 2/3 (§5, §6.1, §7.1, §7.2, §13), RFC 8949 (CBOR), RFC 9052/9053 (COSE)
and .NET's `System.Security.Cryptography`; no other project's code read.

## Decisions

- **Hand-built, no library.** SFE doesn't use ASP.NET Core Identity (no `UserManager`, no Identity stores: its
  accounts are `AccessService` + `SfeSession` rows), so .NET 10's Identity passkeys (`SignInManager`,
  `IUserPasskeyStore`) would mean a second account model. Fido2NetLib (MIT) brings attestation formats, metadata
  service and its own CBOR package for what SFE doesn't use; NuGet downloads are also blocked on the dev machine
  without the owner. Attestation `none` only leaves a small, testable surface: a CBOR reader of WebAuthn's subset
  (~150 lines), COSE keys ES256 (−7) and RS256 (−257) verified by `ECDsa` (DER signatures) and `RSA` (PKCS#1 v1.5).
  EdDSA is not offered (no Ed25519 in .NET's BCL); every browser and authenticator takes ES256.
- **Attestation is not used**: options ask for `none`; a statement some authenticator sends anyway is ignored (SFE
  trusts no maker) and the key is the authenticator data's.
- **RP ID and origin** from `publicAddress` (System › Start-up), as single sign-on's redirect: its host is the RP ID
  (punycode, lower case), its scheme + host + port (when not the default) the one origin taken. http is refused
  except for `localhost`; an IP address is refused (WebAuthn needs a domain). **Without a public address** only a
  request at Host `localhost` whose connection is loopback gets RP ID `localhost` and the request's own origin (a
  local proxy's forwarded visitors are not loopback after `UseForwardedHeaders`). Never the Host header otherwise.
  Why it can't work is a sentence (`PasskeySites.NoAddress/NotHttps/IpAddress`) shown on My account; the sign-in page
  simply doesn't offer the button.
- **A passkey is also a second step.** An account with a passkey has its second step on (`SecondStepWays`: TOTP or a
  passkey): a password sign-in answers the ticket with `secondStepCode` / `secondStepPasskey`, and either finishes it;
  a passkey meets `RequireSecondStep` (`SecondStepGuard` asks `SecondStepWays`; `me/passkeys` stays open under it);
  the exposure item `administrators-without-second-step` counts a passkey. A passwordless sign-in (UV required) is
  never asked SFE's second step: the authenticator checked possession and the person. This replaces the 2026-12
  audit's "the second step is TOTP only" ([security](../development/security.md#decisions-of-the-2026-12-audit)).
- **Ways back:** an administrator's "Reset its second step" (`DELETE access/users/{id}/second-step`) and the console
  recovery remove the TOTP **and every passkey** (`SecondStepWays.ResetAsync`), else a lost phone would still lock
  the password out. Turning TOTP off on My account keeps the passkeys.
- **Local accounts only** (`SessionUser.IsLocal`): directory, OIDC and proxy accounts sign in at their source; a
  passkey would skip it (a person disabled at the provider would still get in). `me/passkeys` answers 403 to them;
  a passkey of an account no longer local signs nobody in. **Server administrators may use passkeys.**
- **Adding and removing need the password typed again** (as the e-mail and TOTP turn-off): a stolen session can't
  leave a passkey behind for later (a passkey outlives a password change), nor remove the owner's. Renaming needs
  nothing. Wrong passwords there are counted under `name + "\u0001passkey"` per address.
- **Right `account.password`** for `me/passkeys` (a way to sign in, as the password); session only. No new right.
- **Conditional UI (autofill) not built**: it needs a challenge at each sign-in page load, which would spend the
  sign-in rate limit (10 a minute per address) for nothing; the sign-in page has a button instead, shown only when
  some account has a passkey and the page can use them (`SessionInfo.Passkeys`).
- **User handle**: 32 random bytes per account, the same for all its passkeys (the first passkey's; kept on each row,
  no column on `Users`), never the account's id or name. Authenticators replace a passkey of the same handle, so
  `excludeCredentials` lists the account's passkeys and a second one on the same device is refused by the browser
  (`InvalidStateError`, told as "already has a passkey").
- At most 20 passkeys per account; names ≤ 100 characters (control characters dropped, empty → "Passkey").

## Table `Passkeys` (accounts database, migration `Passkeys`; SQLite at start)

`Id`, `UserId` (cascade), `Key` (64 hex: SHA-256 of the credential id, unique: found by bytes on every provider),
`CredentialId` (≤ 1023 bytes), `PublicKey` (COSE, ≤ 2048), `UserHandle` (≤ 64), `SignCount` (bigint), `Name`,
`Aaguid` (null when all zeros), `Transports` (known words, comma-separated), `Created`, `LastUsed`.
`PasskeyStore` keeps "has any" per account and "any on the server" in memory, forgotten on removal.

## Ceremonies

- **Challenges** (`PendingPasskeys`): 32 random bytes, base64url; 5 minutes (the browser's timeout too); taken by
  the first answer naming them whatever its outcome; 1000 waiting at most (then 503). Each is tied to what asked:
  adding → the session's row id; signing in and the second step → the browser's `sfe.passkey` cookie (32 random
  bytes hex, HttpOnly, SameSite Strict, path `/api`, 5 minutes, per port like the session cookie). The party (RP ID,
  origin) is kept with the challenge, so the answer is checked against what was offered.
- **Adding** `POST me/passkeys/options {password}` → creation options (rp, user handle, ES256 then RS256,
  `excludeCredentials`, resident key required, UV required, attestation none); `POST me/passkeys {name,
  credential}`: §7.1 — `webauthn.create`, challenge, origin, not cross-origin, rpIdHash, UP, **UV**, BE/BS
  consistent, attested credential with an ES256/RS256 key; credential id unknown on the server.
- **Sign-in** `POST session/passkey/options` (no allow list, UV required) → `POST session/passkey {credential,
  remember}`: §7.2 — credential known, `userHandle` = the passkey's, `webauthn.get`, challenge, origin, rpIdHash, UP,
  **UV**, signature over authData ‖ SHA-256(clientDataJSON), counter rule; then the account: enabled, local, an
  administrator in Local mode; `SignInCompletion` as after a password (no weak-password notice).
- **Second step** `POST session/second-step/passkey/options {ticket}` (the account's passkeys allowed, UV
  preferred) → `POST session/second-step/passkey {ticket, credential}`: the ticket as for codes, the passkey must be
  the ticket account's, UV not required (the password was the first factor).
- **Counter** (`SignCounters`): 0 after 0 is fine (synced passkeys); above the last is fine; 0 after a count is
  taken and logged; anything else is refused and logged ("may have been copied").
- Every route is under the sign-in rate limit except list and rename; a passkey sign-in costs 2 of the 10 a minute.

## Threats and answers

Tests in `PasskeyRouteTests` (routes), `PasskeySecondStepTests` (second step, reset, upgrade, exposure),
`PasskeyChecksTests` (each check's reason, CBOR, counters) unless said.

| Threat | Answer | Test |
|---|---|---|
| **Phishing site relaying to SFE** | the browser signs only for the RP ID of the page; SFE checks rpIdHash and the exact origin from `publicAddress` | another origin, another RP ID, http, another port |
| **Host header forging the RP** | RP ID and origin never from Host, except loopback connections at `localhost` without a public address | without a public address: refused from elsewhere, `localhost` from 127.0.0.1 |
| **Replayed assertion** | challenge single use, taken by its first answer | the same answer twice |
| **Late answer** | 5 minutes (`TimeProvider`) | after 5 minutes and a second |
| **Challenge carried to another browser (login CSRF)** | sign-in challenges tied to the HttpOnly `sfe.passkey` cookie; adding ones to the session row | options in one browser, answer in another |
| **Cloned authenticator** | the counter must grow (0 always allowed for synced passkeys, logged when it drops to 0) | 5→6, then 3 (refused), then 0 (taken) |
| **Stolen phone without its lock** | UV required to add and to sign in without a password | UV off: refused both |
| **Answer of another ceremony** | `type` must be `webauthn.get` / `webauthn.create` | a create answer to a get |
| **Another account's passkey after a password** | allowed only when it is the ticket account's | Ann's passkey for Sam's ticket |
| **Guessing / spraying** | sign-in rate limit; refused answers counted per address (`\u0001passkey`), second-step ones as wrong codes | three bad answers, then even a good one waits |
| **Stolen session adds a passkey** | the password typed again to add and to remove | wrong password refused |
| **Removed passkey, disabled account** | the row is gone; the account is checked after the signature | both refused |
| **Directory / SSO accounts bypassing their source** | local accounts only (403 on `me/passkeys`, refused at sign-in) | – (code path shared with `IsLocal`) |
| **Lost passkeys lock the owner out** | administrator's reset and console recovery remove them | reset → password alone signs in, passkey refused |
| **Malformed CBOR / keys** | only WebAuthn's CBOR subset (no floats, tags, indefinite lengths, duplicate keys; depth 8, 1024 items, lengths checked); P-256 point on the curve; RSA 2048–4096 | each in `PasskeyChecksTests` |
| **Framed page** | `crossOrigin: true` refused (and `X-Frame-Options` already) | – |
| **Challenge flood** | rate limit, 1000 pending at most | – |

Known limits, for the user docs: a passkey synced to a cloud account is as safe as that account; whoever holds an
unlocked device with the passkey signs in; the e2e covers Chromium only (WebKit has no virtual authenticator).
