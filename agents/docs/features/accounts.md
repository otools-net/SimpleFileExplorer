# Accounts, groups, sign-in directories

Code: `src/Sfe.Core/Access/` (`AccessService`, `SignInService`, `IUserDirectory`, `LocalUserDirectory`,
`PasswordHashing`, `AccessChanges`), `src/Sfe.Api/Endpoints/UserAccounts/AccessEndpoints.cs`; client `src/app/access/`
(People: Accounts, Groups, GuestAccess; Libraries), `src/app/account/` (LoginPage, AccountSection). Sessions:
[sessions-and-pipeline.md](../architecture/sessions-and-pipeline.md).

- **E-mail address** (plan 2.1, [mail](mail.md)): `Users.Email` (254, not unique: a family may share one) and
  `Users.EmailConfirmed` (null while not confirmed; only a confirmed address will receive resets). `UserInput.Email`:
  null **keeps** it (older callers never erase it), empty removes it, an address replaces it, checked by
  `MailAddresses.IsAddress` (`AccountEmails`). Set by an administrator it is confirmed at once (D6); the same address
  in another case keeps its confirmation. Nullable columns: SQLite gets them at start, upgrades read them empty.
- **Address changed by an administrator** (plan 2.2): `AccessEndpoints.UpdateUser` compares before and after
  (`AccountEmailChanges.Report`): a security line (set / changed / removed, by whom; never the addresses), and a
  notice queued to the old address when it was confirmed (`AccountEmailNotices.Changed`: never names the new one).
  The account editor's field sends the address trimmed, empty to remove; a space administrator's update of a shared
  account sends no `email`, so it stays.
- **New password asked** (plan 4.1): `Users.PasswordChangeAsked` (nullable date, migrations `PasswordChangeAsked`,
  SQLite at start), set by `UserInput.AskPasswordChange` with a password (never for a guest: `account.password` is not
  a guest right, it would be stuck), cleared by any password set without it (the own change, a reset by mail, the
  console recovery). `SessionUser.PasswordChangeRequired` (local accounts) feeds `PasswordChangeGuard` (after
  `SecondStepGuard`; cookie sessions only, open: `session`, `config`, `help`) → 403 `password-change-required`, and
  `SessionInfo.PasswordChangeRequired`. Client: the sign-in page goes straight to `password-change` (else the app
  shell's first calls would all be refused first), `api-redirect` opens it on the 403. An account in no space can't
  change its password either (no `account.password`): it waits until it is put in one, as it would to browse.
- **Second step reset** (plan 4.3): `Users.SecondStepAsked` (nullable date, migrations `SecondStepAsked`), set by
  `DELETE access/users/{id}/second-step?askNew=true` (even with none: then 204, not 404), cleared by
  `me/second-step/confirm` (`AccessService.SetSecondStepAskedAsync`, which renews the session cache: `SecondSteps`
  doesn't). `SessionUser.SecondStepAsked` makes `SecondStepGuard` refuse whatever `RequireSecondStep` says.
  `AccountNotices` mails the confirmed address when an administrator resets the second step or sets the password
  (not one's own, from the editor).
- **Own address** (plan 2.3, `OwnEmailEndpoints`, `me/email`: GET, POST begin, `confirm`, DELETE with the password
  in the body; right `account.password`, session-only, local accounts only): begin and remove need the password
  typed again. The new address waits in `EmailConfirmations` (memory, one per account, 15 min, a code a minute at most,
  dropped after 5 wrong codes; `PendingEmail`), never in `Users`: so nothing reaches it before it is confirmed. The code
  mail is `AccountEmailNotices.ConfirmationCode` (`GeneratedSetupCode` format); `Begin` keeps the address waiting only
  when the queue took the mail. Wrong passwords and codes go to `SignInThrottle` under `name + "email"`, the routes
  under the sign-in rate limit (10 a minute per address: tests stay under it). Confirm / remove go through
  `AccessService.SetOwnEmailAsync` then `AccountEmailChanges.Report(byAdministrator: false)`. Remove is a `DELETE`
  with the password in the body (the owner's choice): `[FromBody]` on the route (minimal APIs infer no body for
  DELETE), the client's `delete()` takes a body. Client: `account/own-email.component`, sub-page `email`.
- **Sessions as rows** (audit B6, plan 5.2a): table `Sessions` (32 random hex id, account, made, last use, address,
  browser in a few words: `BrowserNames`), the id in the cookie (`SfeSession.SessionClaim`). `SfeSession.SignInAsync`
  makes the row (a renewal keeps it), `SignOutAsync` removes it; the cookie's check (`ValidateAsync` →
  `CheckRowAsync`) asks `SessionRows` from memory, the database only for an id not seen since start, the last use
  written at most every 5 minutes; a cookie of 2.0 (no claim) adopts a row and is written again. Every removal goes
  through `SessionRows` (its memory), never `SessionStore` alone. `ExpiredRowSweep` removes rows unused for
  `SessionDays` + 1, hourly. Listed and ended one by one (5.2b, `SessionListEndpoints`, session-only): `me/sessions`
  (`account.sessions`, `current` marks the caller's) and `access/users/{id}/sessions` (`AccountReach`: the rule of
  passwords). Sign out everywhere, one's own new password and an administrator's applied change of password, status
  or kind remove the rows too (the caller's kept when it is theirs). Client: `account/sessions.component.ts`.
  New addresses (5.2c): `UserSession.FromNewAddress` (migration `SessionAddresses`) set at creation when the account
  has other sessions and none from that address; `GET me/sessions/new-sign-ins` (two weeks, five, not the caller's);
  the client's `NewSignInNotices` (started by `App`) tells each once per browser (ids kept in local storage).
- **Second step** (audit B3, plan 5.3): `Totp` (RFC 6238 by hand, HMAC-SHA1, 6 digits, 30 s, ±1 step; RFC vectors in
  `TotpTests`), `Base32`, `SecondSteps` (table `SecondSteps`, migration `SecondSteps`: the secret protected by
  `ISecondStepProtector` = `SecondStepSecrets`, purpose `Sfe.SecondStep.v1`; on once `Confirmed`; `LastStep` so a
  code is taken once; ten recovery codes, SHA-256 hashes, each once). Sign-in (5.3b, `SecondStepEndpoints`): a right
  password of an account with one answers `SessionInfo.SecondStep`, a ticket (`SecondStepTickets`: account, stamp,
  remember, known device, password weak; 5 minutes, Data Protection), and no cookie; `POST session/second-step`
  (anonymous, sign-in rate limit) takes it with a code or recovery code, wrong ones counted under the name and a control
  character + `second-step` and the address (or the known device); then `SignInCompletion` as after a password. Own:
  `me/second-step` (GET, POST begin, `confirm`, `off` with password + code; right `account.password`). Ways back:
  `DELETE access/users/{id}/second-step` (`AccountReach`), and the console's recovery turns it off. Tokens and the
  fast sign-in link don't ask for it (D3). Client (5.3c): `account/second-step.component` on its own page,
  My account › Second step at sign-in (`page=second-step`; the search finds it by the sub-page's `words`: 2FA, TOTP…)
  (the QR code drawn by the `qrcode` package, loaded on demand: a CommonJS package, so its functions may sit under
  `default`; its own type declaration in `src/types/qrcode.d.ts`, since `@types/qrcode` brings Node's types into the
  app), the sign-in page's code form (`secondStep` of the answer), "Turn off its second step" in the account editor.
  e2e: the spec makes an account per device and turns its second step on through the API (`fixtures/totp.ts`), then
  types the next time step's code (the one that turned it on is used). Required (5.3d): `Sfe:Security:RequireSecondStep` (configuration only, as
  security options), `SecondStepGuard` after `RequestGuard`: a cookie session it concerns without one gets 403
  `second-step-required` on every `/api/v1` route but session, config, help and `me/second-step`; the client opens
  `/second-step` (`second-step-page.component`). `SecondSteps.IsOnAsync` keeps its answers in memory (set on confirm
  and turn-off). Exposure item `administrators-without-second-step` (`SecondStepItem`, from the route; the checklist's
  "ready" ignores it).
- **Passkeys** (F3): table `Passkeys`; a passkey signs a local account in without a password and is also a second
  step (`SecondStepWays`: TOTP or a passkey; the reset and the console recovery remove both): [passkeys](passkeys.md).
- **Known device** (`KnownDevices`, audit B4, decision D4): each sign-in sets `sfe.device` (HttpOnly, SameSite
  Strict, a year), its payload protected: account id, security stamp, random device id, date. A sign-in carrying a
  valid one for the name typed (same account, same stamp, enabled, under a year) is counted under
  `KnownDevices.ThrottleKey(device)` instead of the address, and `ValidateAsync(…, knownDevice: true)` neither refuses
  it for the account's lock nor counts its failures towards it. A new stamp (password, sign out everywhere, status)
  forgets every device. Nothing stored.
- **Sign out everywhere** (`AccessService.EndSessionsAsync`: a new stamp): `POST session/sign-out-everywhere` (right
  `account.sessions`, since 18, Members) renews the caller's session; `POST access/users/{id}/sign-out`
  (`tenant.members` / `server.users`, session-only) follows the rule of passwords (`OwnedBy`). Security lines for
  both. Client: `account/sign-out-everywhere.component.ts` on My account › Password and in the account editor
  (not for an account the space shares: `limited`). Tokens stay (their own revoke).
- **Password rules** (`PasswordRules`, audit B3): length (`MinimumPasswordLength`; an administrator's, server
  administrator or member of a space's Administrators, `AdministratorMinimumPasswordLength` 12), not among the
  10 000 commonest (`Access/Passwords/CommonPasswords/`, SecLists, MIT, an embedded resource read once, compared
  lower-cased), not the account's name. Checked by `AccessService.NewPasswordErrorAsync` on create, update (with the
  groups and server-administrator status it will have), one's own change and recovery (an update). At sign-in only, the
  password typed is checked again: `SessionInfo.PasswordWeak`, and the sign-in page shows `tellWeakPassword`'s
  notice (a link to My account › Password); never refused.
- **Directories:** `SignInService` asks the `IUserDirectory`s in `Sfe:Security:Directories` order (empty = local);
  `DirectoryStatus.Unknown` passes to the next. A non-local account gets a `Users` row on first sign-in (Source +
  ExternalId), its groups with an `ExternalName` follow the directory's groups at each sign-in.
- **Recovery** (`AccountRecovery`, `POST api/session/recovery[/complete]`, login page): one-time code per enabled
  local server administrator, 15 min, same code until it expires (others can't replace it), no attempt limit (79 bits
  + the sign-in rate limit), printed with `Console.Out` and written to `recovery-code.txt` beside the setup code file
  (in `ServerFiles`), never logged; printed only when the code is new (`RequestAsync`'s `New`). The request's
  security line: always for a new code, repeats at most once a minute per name, other names at most once a minute
  in all with how many were left out (`RecoveryNotices`, memory only). Completing = `UpdateUserAsync` with the new
  password + `Unlock` (new stamp ends other sessions). The request answers the same for every name.
- **Single sign-on** (OpenID Connect, F2.1): not an `IUserDirectory` (no password reaches SFE); accounts it creates
  have `Source = "oidc"`, links in `ExternalLogins`, groups through `DirectoryGroups.Sync` as directories; its
  sessions carry `sfe:via = sso` and skip `SecondStepGuard`: [single-sign-on](single-sign-on.md).
- **Proxy sign-in** (F2.2): a trusted proxy's header; accounts linked by name or created (`Source = "proxy"`), never a
  server administrator; sessions `sfe:via = proxy:<key>` follow the header: [proxy-sign-in](proxy-sign-in.md).
- Only `LocalUserDirectory` exists (account lockout after `AccountLockoutFailures`, PBKDF2-SHA512 210k with rehash of
  older hashes); the per-address throttle is the Api's `SignInThrottle`.
- **Space administrators** (`tenant.members` without `server.users`) only touch accounts already in a group of their
  space: `AccessEndpoints` 404s the others, keeps a shared account's other fields, and passes `membersOfTenantOnly` to
  the group methods. An account in their space alone (`OwnedBy`) is fully theirs (password too), so any route putting
  outside accounts into a space's group must stay server-wide.
- Rights of an account: [rights.md](rights.md).
