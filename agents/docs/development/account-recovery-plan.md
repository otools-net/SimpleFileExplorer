# Plan: account recovery by e-mail, and resets by an administrator

Source: the owner's request (2026-12-01): "e-mail recovery for the accounts; an administrator should be able to reset
the password / TOTP of an account". Checked against `edge` on 2026-12-01. Delete this plan once its last step is done,
moving what stays true into [accounts](../features/accounts.md) and a new feature note `mail.md` (see
[AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

## What exists already (don't redo)

- **Console recovery** (`AccountRecovery`, `POST session/recovery[/complete]`): enabled local server administrators
  only, a one-time code shown on the server's console and in `recovery-code.txt`, 15 minutes, memory only. It stays:
  it is the way back with no mail configured.
- **Account editor** (`access/account-editor.component`, `PUT access/users/{id}`): an administrator types a new
  password (signs the account out everywhere), ticks Unlock, "Turn off its second step"
  (`DELETE access/users/{id}/second-step`), "Sign out everywhere". Space administrators within `AccountReach` /
  `OwnedBy` (the rule of passwords).
- **Second step** (`SecondSteps`, `SecondStepGuard`): recovery codes; `Sfe:Security:RequireSecondStep` already leads an
  account without one to `/second-step` and blocks the rest.
- **Missing:** any e-mail address, any mail sending, a password the account must change at next sign-in, a second
  step the account must set up again, a reset where the administrator never knows the new password.

## Defaults taken (owner to confirm; change here before the step concerned)

- **D1 — mail library: MailKit** (MIT, the maintained SMTP client; `System.Net.Mail.SmtpClient` is marked obsolete for
  new code). Two transports: `Smtp`, and `Folder` (each message written as an `.eml` file: for tests, e2e, and
  installs that relay mail by other means).
- **D2 — the reset form asks for the account's name**, not the e-mail address: addresses need not be unique (a family
  sharing one), and the answer is the same whatever is typed (no account enumeration).
- **D3 — a code, plus a link when the public address is known.** The mail always carries a code (the
  `GeneratedSetupCode` format, as the console recovery) typed on the sign-in page; a link only when
  `Sfe:PublicAddress` is set (new, server level). **Never** built from the request's `Host` (host-header poisoning:
  a stranger would get links pointing at their server). The link carries the code after `#` (not sent to the server
  or kept in proxy logs); the page posts it.
- **D4 — e-mail never skips the second step.** After a reset by mail, signing in still asks for the TOTP code; lost
  both = a recovery code, else an administrator. The reset does unlock the account and give it a new security stamp
  (ends sessions, forgets known devices).
- **D5 — who may reset by mail:** every enabled local account with a **confirmed** address, server administrators too
  (`Sfe:Mail:ResetFor`: `Nobody` / `Users` (not administrators) / `Everyone`, default `Everyone`). Accounts of another
  sign-in directory never (their password is not ours).
- **D6 — an address set by an administrator counts as confirmed** (they can already set the password); one set by the
  account itself is confirmed by a code mailed to it. Changing it mails a notice to the old address.
- **D7 — own address under the right `account.password`** (one's own sign-in details), no new right; the
  administrator's side under the rights of the account editor (`tenant.members` / `server.users`, `AccountReach`).
- **D8 — mail settings editable on the administration page** (server level, server administrators only), and in the
  configuration / environment (Docker). The SMTP password protected with Data Protection (purpose `Sfe.Mail.v1`, as
  `ConnectionCredentials`), never sent back to the client (a "keep" placeholder, as passwords in the account editor).
- **D9 — mail texts in UK English** ([ui-texts](ui-texts.md)), plain text + simple HTML, no external image or URL
  ([fully-local](fully-local.md) holds for mails too); translation later with the client's.
- **D10 — version:** a feature, so a minor version after 2.0.0 (2.1), unless the owner wants it in 2.0.

## How to work this plan

- A session takes the first unticked step whose dependencies are ticked; ticked in the commit that does it, with a
  few words worth knowing (as in [release-2.0-plan](release-2.0-plan.md)).
- Each step: tests (.NET on Linux in WSL when changed), changelog line, user docs with screenshots, migration path on
  SQL Server, PostgreSQL and SQLite ([production-upgrades](production-upgrades.md), [database](database.md),
  [postgres](postgres.md)), a right for every route, OpenAPI baseline written again for additive routes
  ([api-versioning](api-versioning.md)), `Sfe.Client` facade where it covers accounts ([client-library](../features/client-library.md)).

## Progress

### Phase 1: mail sending

- [x] **1.1 Mail options and sender** (M). `MailOptions` (`Sfe:Mail`: `Transport` `None`/`Smtp`/`Folder`, `Host`,
  `Port`, `Security` `Auto`/`StartTls`/`Tls`/`None`, `UserName`, `Password`, `From`, `FromName`, `Folder`), `IMailSender`
  with `SmtpMailSender` (MailKit; connect 10 s, send 60 s, as `OutboundPolicy`'s timeouts) and `FolderMailSender`.
  **`MailQueue`**: a bounded `Channel` and a background worker; requests never wait for SMTP (the answer time must not
  tell whether a mail was sent: D2), a few retries then a log line, nothing stored on disk (codes are in the mails).
  Settings schema entries ([settings-new-key](../features/settings-new-key.md)), the password protected (D8) and
  migrated from plain configuration as is. Tests: `FolderMailSender` output, queue (full, retries, shutdown), options
  validation; a fake SMTP listener in-process for `SmtpMailSender` (or MailKit's own test seams).
  *Done:* MailKit **5.0** (`SendRequest`); the address is `FromAddress`; `Folder` and `Password` configuration only;
  `Auto` requires STARTTLS off 465; checks per value, completeness in `MailOptions.Problem()`; the E-mail tab and
  sub-page (System › E-mail) with a short docs section already there (no screenshot yet: 1.2 adds the password
  field and the test button, then the screenshot); `MailPassword` written, no route yet. Notes in
  [mail](../features/mail.md).
- [x] **1.2 Administration › E-mail page and test mail** (S–M). Form for 1.1's settings (server administrators),
  `POST admin/mail/test` (right `server.settings`, rate limited) sending to the caller's address or one typed, its
  error shown as SMTP said it. Live check in Docker with **Mailpit** (`agents/tools/mail-check/`, README; memory:
  providers checked on real servers): STARTTLS, TLS, auth, a refused login. Exposure item `mail-without-tls`
  (Notice) ([exposure-check](../features/exposure-check.md)). User docs: `docs/administration/mail.md` (a home
  provider's SMTP, an app password for Gmail / Outlook, the folder transport).
  *Done:* routes `mail`, `mail/password` (session-only), `mail/test` (no `admin/` prefix in this API); the test sends
  to an address typed (accounts have none before 2.x: prefill it then). Docs in `system.md#e-mail` (where the page's
  help points), not a `mail.md`. Mailpit check: 5 live tests, all passed; certificates pinned through
  `SmtpMailSender.CertificateCheck`.

### Phase 2: e-mail addresses on accounts

- [x] **2.1 Address in the database** (S–M). `Users.Email` (nullable, 254), `Users.EmailConfirmed` (date, nullable);
  migrations SQL Server + PostgreSQL, SQLite path; backups carry them ([backups](../features/backups.md));
  `UserInfo` / `UserInput` additive fields; checked with MailKit's `MailboxAddress.TryParse` plus length; path of an
  upgrade = nulls (nothing to do).
  *Done:* migration `AccountEmail` (both providers); `UserInput.Email` null keeps, empty removes (older callers never
  erase it); an administrator's address confirmed at once already here (D6), so 2.2 is the editor field, log line
  and notice; space administrators can set it within `AccountReach` as they set passwords. Backups copy whole
  databases: nothing to add. `Sfe.Client`'s facade has no accounts: Kiota's models regenerated only.
- [x] **2.2 Set by the administrator** (S). Account editor field (D6: confirmed at once), security log line, a notice
  mailed to the old address when it changes. Space administrators within `AccountReach`. Client spec, docs.
  *Done:* `AccountEmailChanges` (Api) after `PUT access/users/{id}`, `AccountEmailNotices` (Core, reusable by 2.3
  with `byAdministrator: false`); the notice only to a confirmed old address, never naming the new one; no line nor
  notice on creation. No route change: OpenAPI and `Sfe.Client` untouched. The docs seed gives `sam` an address.
- [x] **2.3 Set by the account itself** (M). My account › E-mail (`me/email`: GET, `POST` begin → code mailed,
  `POST confirm`, `DELETE`; right `account.password`, password typed again to change it). Unconfirmed address kept
  apart until confirmed (a pending address never receives resets). Code 15 min, memory, attempts under the sign-in
  rate limit. Admin search words (e-mail, mail, address). Docs `my-account.md` with screenshot.
  *Done:* removal is `POST me/email/remove` with the password (as `me/second-step/off`), not `DELETE`; the address
  waits in memory (`EmailConfirmations`), never in `Users.Email`, so `EmailConfirmed` stays set whenever there is an
  address; directory accounts are refused (an administrator sets theirs). The new texts follow the `user-texts`
  skill, and the 2.2 texts were rewritten to it.

### Phase 3: password reset by e-mail

- [x] **3.1 Reset codes** (M; after 1.1, 2.1). Generalise `AccountRecovery`'s code store (`RecoveryCode`, memory,
  one code per account until it expires, used once) into a shared `ResetCodes` used by both the console recovery and
  mail resets (a refactoring commit first, behaviour unchanged). Mail reset: 30 minutes, tied to the account's
  security stamp (a password changed meanwhile voids it), D5's `ResetFor`, local enabled accounts with a confirmed
  address only. Tests: expiry, single use, stamp change, disabled / directory accounts, `ResetFor`.
  *Done:* refactoring commit `ResetCodes` first; `MailResets` (Request / Complete / `IsOn`), `mail.resetFor` on the
  E-mail page too (D8), a request again mails the same code. No route yet: 3.2. Notes in [mail](../features/mail.md).
- [x] **3.2 Routes** (M). `POST session/password-reset` (anonymous, sign-in rate limit + its own per-name limit,
  **same answer and same time for every name**: the work queued, D2) and `POST session/password-reset/complete`
  (code + new password through `PasswordRules`; unlock, new stamp, D4: a second step still asked at the next sign-in).
  Security log lines rate limited as `RecoveryNotices`. A mail "your password was changed" after it. Session-only
  routes list: no token may call them. One route for both kinds of code, or the console recovery kept on its own
  routes as aliases ([api-versioning](api-versioning.md): no break). Tests in `ApiTests`: enumeration, limits,
  TOTP still asked, sessions ended, known devices forgotten, nothing logged with the code.
  *Done:* own routes (`PasswordResetEndpoints`), the console recovery's kept; `complete` answers 204 without signing
  in (simplest way to keep D4: the client signs in next). Known devices follow the stamp (`KnownDevices`), so the
  new stamp forgets them; no test of its own. Tests in `PasswordResetRouteTests` (not `ApiTests`).
- [x] **3.3 Sign-in page** (M). "Forgot your password?" shows the reset form when mail resets are on
  (`GET config` tells it, additive), the console recovery otherwise (as today) and when the account has no address;
  the code form; `Sfe:PublicAddress` setting (D3) and the `/reset#code` page. Phone e2e: the whole reset with the
  `Folder` transport reading the code ([testing-e2e](testing-e2e.md)). Docs + screenshots.
  *Done:* the flag is on `GET session` (`PasswordResetByMail`), not `GET config`: the sign-in page loads the session
  only. The address is `Sfe:Mail:PublicAddress` (with the mail settings, on the E-mail page), not `Sfe:PublicAddress`.
  The link carries the name too (`#u=…&c=…`). Notes in [mail](../features/mail.md).

### Phase 4: resets by an administrator

- [x] **4.1 Change of password required** (M). `Users.MustChangePassword` (migrations); the editor's new-password
  field gets "Ask for a new password at next sign-in" (ticked by default when it is someone else's account). Sign-in
  answers `SessionInfo.PasswordChangeRequired`; a `PasswordChangeGuard` (as `SecondStepGuard`: 403
  `password-change-required` on every route but session, config, help and `PUT session/password`); the client opens a
  change page. Cleared by the account's own change. Tokens not concerned (as D3 of the second step). Tests both
  sides, e2e on a phone.
  *Done:* the column is `PasswordChangeAsked` (a nullable date: SQLite adds nullable columns only, and it says
  when); never for a guest account. The sign-in page opens the change page itself. No screenshot of the change page
  (the docs server is Local: only administrators sign in); described in `signing-in.md`.
- [x] **4.2 Reset sent or handed over** (S–M; after 3.1). In the editor: "Send a reset e-mail" (account with a
  confirmed address) and, without mail, "Make a reset code" shown once to the administrator to pass on (same
  `ResetCodes`, 24 hours). `POST access/users/{id}/password-reset` (`AccountReach`, session-only, security line).
  The administrator never learns the new password.
  *Done:* body `{byMail}`; the mail ignores ResetFor; completing takes either kind (`ResetKind.Handed`); the editor
  shows the code with a link; "Have a code from an administrator?" on both sign-in forms. No e2e of its own (the
  sign-in side is the reset's, covered by 3.3's).
- [x] **4.3 Second step reset** (S). "Turn off its second step" becomes "Reset its second step" with a tick "Ask them
  to set up a new one at next sign-in" (`Users.MustSetUpSecondStep`, migrations; `SecondStepGuard` honours it besides
  `RequireSecondStep`; cleared on confirm). Mail to the account when an administrator changed its password or reset
  its second step (if it has an address). Docs: `docs/administration/` accounts page.
  *Done:* the column is `SecondStepAsked` (nullable date, as 4.1's); `askNew` is a query parameter of the existing
  `DELETE` (additive); it may ask an account that has none. Notices only to a confirmed address.

### Phase 5: closing

- [x] **5.0 Owner's changes** (S). `Sfe:Mail:PublicAddress` → `Sfe:PublicAddress` (server setting, its own key and
  right `server.settings`; the E-mail page may still show it), `POST me/email/remove` → `DELETE me/email` (both not
  released yet: no alias needed, but the OpenAPI baseline's removal is written again). Before it, the
  `formats.spec.ts` fix in its own commit.
  *Done:* key `publicAddress` (`SfeOptions`, `EditableSettings`, checked in `SettingsService.Validate`), still on the
  E-mail tab; `MailResets` reads it from `SettingLayers.ServerLevel()`. `DELETE me/email` takes `[FromBody]` (minimal
  APIs infer no body for DELETE); the client's `delete()` takes an optional body. The flaky spec was module state, not
  timing: a connection spec left `placeFormatsOnly` on.
- [ ] **5.1 Review and docs** (S). Security note: add the reset flows to [security](security.md)'s vectors (enumeration,
  host header, code guessing, mail bombing a user) and attack them from outside as plan 7.1 of the exposure work did;
  [server-modes](../features/server-modes.md) matrix (mail resets in Local mode); feature notes written, this plan
  deleted with its index line; version per D10 (2.0). Owner's choices: a scripted local attack tool, the whole .NET
  suite on Windows, Linux (WSL) and PostgreSQL 18.

## Decisions

- Owner, 2026-12-01: **D10 → 2.0** (not 2.1): these features ship with the 2.0 release. D5 (`ResetFor` default
  `Everyone`) and D6 (an administrator's address confirmed at once) confirmed; the other defaults stand as built.
- Owner, 2026-12-01, changes of the build undone (step 5.0 below): the address for links is **`Sfe:PublicAddress`**
  (server level, as D3 said), not `Sfe:Mail:PublicAddress`; removing one's own address is **`DELETE me/email`**
  (password in the body), not `POST me/email/remove`. Kept as built: dates `PasswordChangeAsked` /
  `SecondStepAsked`, the flag on `GET session`.
- Owner, 2026-12-01, for the closing: attacks scripted against a local server (a committed tool in
  `agents/tools/`); the whole .NET suite on PostgreSQL 18, on Windows and on Linux (WSL); the flaky
  `formats.spec.ts` fixed in its own commit first.
- 1.1: `Sfe:Mail:Folder` is configuration only (a folder the server writes to is never chosen from the web), and
  `MailSecurity.Auto` never falls back to plain text (STARTTLS required unless `None`).
